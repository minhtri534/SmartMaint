using SmartMaint.Api.Modules.Assets;
using Microsoft.EntityFrameworkCore;
using SmartMaint.Api.Common.Security;
using SmartMaint.Api.Common.Storage;
using SmartMaint.Api.Data;
using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Buildings;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Entities.Core;
using SmartMaint.Api.Modules.Audit;
using SmartMaint.Api.Modules.Facilities.Dtos;

namespace SmartMaint.Api.Modules.Facilities;

internal sealed class FacilityService(
    AppDbContext db, IBuildingScope scope, IAuditService audit, TimeProvider clock, ICurrentUser currentUser, IFileStorage storage)
    : IFacilityService
{
    private static readonly CaseStatus[] Finished = [CaseStatus.Closed, CaseStatus.Rejected, CaseStatus.Cancelled];

    /// <summary>The asset category whose assets are counted as lifts (seed: "LIFT", Elevators).</summary>
    public const string LiftCategory = "LIFT";

    // ----- read -------------------------------------------------------------------------------------------------

    public async Task<IReadOnlyList<BuildingNodeResponse>> GetTreeAsync(CancellationToken cancellationToken)
    {
        var buildingIds = await scope.GetBuildingIdsAsync(cancellationToken);
        var buildings = await db.Buildings.AsNoTracking()
            .Where(b => b.DeletedAt == null && (buildingIds == null || buildingIds.Contains(b.Id)))
            .Include(b => b.Floors.Where(f => f.DeletedAt == null)).ThenInclude(f => f.Rooms.Where(r => r.DeletedAt == null))
            .OrderBy(b => b.Name)
            .ToListAsync(cancellationToken);

        var roomIds = buildings.SelectMany(b => b.Floors).SelectMany(f => f.Rooms).Select(r => r.Id).ToList();
        var assetCounts = await db.Assets.AsNoTracking()
            .Where(a => roomIds.Contains(a.RoomId) && a.RetiredAt == null)
            .GroupBy(a => a.RoomId)
            .Select(g => new { RoomId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.RoomId, x => x.Count, cancellationToken);

        var lifts = await db.Assets.AsNoTracking()
            .Where(a => roomIds.Contains(a.RoomId) && a.RetiredAt == null && a.Type.Category.Code == LiftCategory)
            .GroupBy(a => a.Room.Floor.BuildingId)
            .Select(g => new { BuildingId = g.Key, Count = g.Sum(a => a.Quantity) })
            .ToDictionaryAsync(x => x.BuildingId, x => x.Count, cancellationToken);

        // Council 21/12: a red dot on the tree where a case is still open (room, its floor and building).
        var openCases = await db.Cases.AsNoTracking()
            .Where(c => roomIds.Contains(c.RoomId) && !AssetService.FinishedStatuses.Contains(c.Status))
            .GroupBy(c => c.RoomId)
            .Select(g => new { RoomId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.RoomId, x => x.Count, cancellationToken);

        return buildings.Select(b => ToNode(b, assetCounts, lifts.GetValueOrDefault(b.Id), openCases)).ToList();
    }

    public async Task<FloorPlanResponse> GetFloorPlanAsync(long floorId, CancellationToken cancellationToken)
    {
        var floor = await db.Floors.AsNoTracking().Include(f => f.Building)
            .SingleOrDefaultAsync(f => f.Id == floorId && f.DeletedAt == null, cancellationToken) ?? throw FacilityErrors.NotFound();
        // A technician has no building of his own: he reads the plan of a floor he has (or had) a case on.
        var allowed = currentUser.Role == UserRole.Technician
            ? await db.Cases.AnyAsync(c => c.AssignedTechnicianId == currentUser.Id && c.Room.FloorId == floorId, cancellationToken)
            : await scope.GetBuildingIdsAsync(cancellationToken) is not { } mine || mine.Contains(floor.BuildingId);
        if (!allowed) throw FacilityErrors.NotFound();

        var url = floor.PlanPath is { } path
            ? (await storage.GetUrlsAsync([path], cancellationToken)).GetValueOrDefault(path)
            : null;
        return new FloorPlanResponse(floor.Id, floor.DisplayName, floor.Building.Name, url);
    }

    // ----- buildings --------------------------------------------------------------------------------------------

    public async Task<BuildingNodeResponse> CreateBuildingAsync(BuildingRequest request, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        await EnsureBuildingNameFreeAsync(name, null, cancellationToken);
        var building = new Building { Name = name, Address = Blank(request.Address) };
        ApplySpecs(building, request);
        db.Buildings.Add(building);
        await db.SaveChangesAsync(cancellationToken);

        audit.Record(AuditTarget.Building, building.Id, AuditOperation.Create, null, Snapshot(building));
        await db.SaveChangesAsync(cancellationToken);
        return await NodeAsync(building.Id, cancellationToken);
    }

    public async Task<BuildingNodeResponse> UpdateBuildingAsync(long id, BuildingRequest request, CancellationToken cancellationToken)
    {
        var building = await db.Buildings.SingleOrDefaultAsync(b => b.Id == id, cancellationToken) ?? throw FacilityErrors.NotFound();
        var name = request.Name.Trim();
        await EnsureBuildingNameFreeAsync(name, id, cancellationToken);

        var before = Snapshot(building);
        building.Name = name;
        building.Address = Blank(request.Address);
        ApplySpecs(building, request);
        audit.Record(AuditTarget.Building, id, AuditOperation.Update, before, Snapshot(building));
        await db.SaveChangesAsync(cancellationToken);
        return await NodeAsync(id, cancellationToken);
    }

    /// <summary>Marks it deleted (meeting note 18/11): only once its floors are gone and no case of it is open.</summary>
    public async Task DeleteBuildingAsync(long id, CancellationToken cancellationToken)
    {
        var building = await db.Buildings.SingleOrDefaultAsync(b => b.Id == id && b.DeletedAt == null, cancellationToken)
            ?? throw FacilityErrors.NotFound();
        var inUse = await db.Floors.AnyAsync(f => f.BuildingId == id && f.DeletedAt == null, cancellationToken)
                    || await db.Cases.AnyAsync(c => c.Room.Floor.BuildingId == id && !Finished.Contains(c.Status), cancellationToken);
        if (inUse)
        {
            throw FacilityErrors.NotEmpty("building");
        }

        building.DeletedAt = clock.GetUtcNow();
        // Its primary is free to be the primary of another building; the assignment stays, so its old cases stay visible.
        foreach (var place in await db.StaffBuildingAssignments.Where(a => a.BuildingId == id && a.IsPrimary).ToListAsync(cancellationToken))
        {
            place.IsPrimary = false;
        }

        audit.Record(AuditTarget.Building, id, AuditOperation.Delete, Snapshot(building), null);
        await db.SaveChangesAsync(cancellationToken);
    }

    // ----- floors -----------------------------------------------------------------------------------------------

    public async Task<FloorNodeResponse> CreateFloorAsync(FloorRequest request, CancellationToken cancellationToken)
    {
        if (!await db.Buildings.AnyAsync(b => b.Id == request.BuildingId, cancellationToken))
        {
            throw FacilityErrors.NotFound();
        }

        var number = request.FloorNumber.Trim();
        await EnsureFloorFreeAsync(request.BuildingId, number, null, cancellationToken);
        var floor = new Floor { BuildingId = request.BuildingId, FloorNumber = number, PlanPath = request.PlanPath };
        db.Floors.Add(floor);
        await db.SaveChangesAsync(cancellationToken);

        audit.Record(AuditTarget.Floor, floor.Id, AuditOperation.Create, null, Snapshot(floor));
        await db.SaveChangesAsync(cancellationToken);
        return new FloorNodeResponse(floor.Id, floor.FloorNumber, floor.DisplayName, [], floor.PlanPath);
    }

    public async Task<FloorNodeResponse> UpdateFloorAsync(long id, FloorRequest request, CancellationToken cancellationToken)
    {
        var floor = await db.Floors.SingleOrDefaultAsync(f => f.Id == id, cancellationToken) ?? throw FacilityErrors.NotFound();
        var number = request.FloorNumber.Trim();
        await EnsureFloorFreeAsync(floor.BuildingId, number, id, cancellationToken);

        var before = Snapshot(floor);
        floor.FloorNumber = number;
        floor.PlanPath = request.PlanPath;
        audit.Record(AuditTarget.Floor, id, AuditOperation.Update, before, Snapshot(floor));
        await db.SaveChangesAsync(cancellationToken);
        return (await NodeAsync(floor.BuildingId, cancellationToken)).Floors.Single(f => f.Id == id);
    }

    /// <summary>Marks it deleted, once its rooms are gone.</summary>
    public async Task DeleteFloorAsync(long id, CancellationToken cancellationToken)
    {
        var floor = await db.Floors.SingleOrDefaultAsync(f => f.Id == id && f.DeletedAt == null, cancellationToken)
            ?? throw FacilityErrors.NotFound();
        if (await db.Rooms.AnyAsync(r => r.FloorId == id && r.DeletedAt == null, cancellationToken))
        {
            throw FacilityErrors.NotEmpty("floor");
        }

        floor.DeletedAt = clock.GetUtcNow();
        audit.Record(AuditTarget.Floor, id, AuditOperation.Delete, Snapshot(floor), null);
        await db.SaveChangesAsync(cancellationToken);
    }

    // ----- rooms ------------------------------------------------------------------------------------------------

    public async Task<RoomNodeResponse> CreateRoomAsync(RoomRequest request, CancellationToken cancellationToken)
    {
        if (!await db.Floors.AnyAsync(f => f.Id == request.FloorId, cancellationToken))
        {
            throw FacilityErrors.NotFound();
        }

        var number = request.RoomNumber.Trim();
        await EnsureRoomFreeAsync(request.FloorId, number, null, cancellationToken);
        var room = new Room { FloorId = request.FloorId, RoomNumber = number, Kind = request.Kind, AreaM2 = request.AreaM2 };
        db.Rooms.Add(room);
        await db.SaveChangesAsync(cancellationToken);

        audit.Record(AuditTarget.Room, room.Id, AuditOperation.Create, null, Snapshot(room));
        await db.SaveChangesAsync(cancellationToken);
        return new RoomNodeResponse(room.Id, room.RoomNumber, 0, room.Kind, 0, room.AreaM2);
    }

    public async Task<RoomNodeResponse> UpdateRoomAsync(long id, RoomRequest request, CancellationToken cancellationToken)
    {
        var room = await db.Rooms.Include(r => r.Floor).SingleOrDefaultAsync(r => r.Id == id, cancellationToken)
            ?? throw FacilityErrors.NotFound();
        var number = request.RoomNumber.Trim();
        await EnsureRoomFreeAsync(room.FloorId, number, id, cancellationToken);

        var before = Snapshot(room);
        room.RoomNumber = number;
        room.Kind = request.Kind;
        room.AreaM2 = request.AreaM2;
        audit.Record(AuditTarget.Room, id, AuditOperation.Update, before, Snapshot(room));
        await db.SaveChangesAsync(cancellationToken);
        return (await NodeAsync(room.Floor.BuildingId, cancellationToken))
            .Floors.SelectMany(f => f.Rooms).Single(r => r.Id == id);
    }

    /// <summary>Marks it deleted, once every asset in it is retired or moved out and no case of it is open.</summary>
    public async Task DeleteRoomAsync(long id, CancellationToken cancellationToken)
    {
        var room = await db.Rooms.SingleOrDefaultAsync(r => r.Id == id && r.DeletedAt == null, cancellationToken)
            ?? throw FacilityErrors.NotFound();
        var inUse = await db.Assets.AnyAsync(a => a.RoomId == id && a.RetiredAt == null, cancellationToken)
                    || await db.Cases.AnyAsync(c => c.RoomId == id && !Finished.Contains(c.Status), cancellationToken);
        if (inUse)
        {
            throw FacilityErrors.NotEmpty("room");
        }

        room.DeletedAt = clock.GetUtcNow();
        audit.Record(AuditTarget.Room, id, AuditOperation.Delete, Snapshot(room), null);
        await db.SaveChangesAsync(cancellationToken);
    }

    // ----- helpers ----------------------------------------------------------------------------------------------

    private async Task EnsureBuildingNameFreeAsync(string name, long? exceptId, CancellationToken cancellationToken)
    {
        if (await db.Buildings.AnyAsync(b => b.Name.ToLower() == name.ToLower() && b.DeletedAt == null && b.Id != exceptId, cancellationToken))
        {
            throw FacilityErrors.BuildingNameTaken();
        }
    }

    private async Task EnsureFloorFreeAsync(long buildingId, string number, long? exceptId, CancellationToken cancellationToken)
    {
        if (await db.Floors.AnyAsync(
                f => f.BuildingId == buildingId && f.FloorNumber.ToLower() == number.ToLower() && f.DeletedAt == null && f.Id != exceptId,
                cancellationToken))
        {
            throw FacilityErrors.FloorTaken();
        }
    }

    private async Task EnsureRoomFreeAsync(long floorId, string number, long? exceptId, CancellationToken cancellationToken)
    {
        if (await db.Rooms.AnyAsync(
                r => r.FloorId == floorId && r.RoomNumber.ToLower() == number.ToLower() && r.DeletedAt == null && r.Id != exceptId,
                cancellationToken))
        {
            throw FacilityErrors.RoomTaken();
        }
    }

    private async Task<BuildingNodeResponse> NodeAsync(long buildingId, CancellationToken cancellationToken) =>
        (await GetTreeAsync(cancellationToken)).Single(b => b.Id == buildingId);

    public static void ApplySpecs(Building building, BuildingRequest request)
    {
        building.AreaM2 = request.AreaM2;
        building.BasementFloors = request.BasementFloors;
        building.StairCount = request.StairCount;
        building.YearInUse = request.YearInUse;
    }

    private static BuildingNodeResponse ToNode(
        Building b, IReadOnlyDictionary<long, int> assetCounts, int lifts, IReadOnlyDictionary<long, int>? openCases = null) =>
        new(
            b.Id,
            b.Name,
            b.Address,
            b.Floors
                .OrderBy(f => FloorOrder(f.FloorNumber)).ThenBy(f => f.FloorNumber)
                .Select(f => new FloorNodeResponse(
                    f.Id,
                    f.FloorNumber,
                    f.DisplayName,
                    f.Rooms
                        .OrderBy(r => r.RoomNumber)
                        .Select(r => new RoomNodeResponse(
                            r.Id, r.RoomNumber, assetCounts.GetValueOrDefault(r.Id), r.Kind, openCases?.GetValueOrDefault(r.Id) ?? 0, r.AreaM2))
                        .ToList(),
                    f.PlanPath))
                .ToList(),
            b.AreaM2,
            b.BasementFloors,
            b.StairCount,
            b.YearInUse,
            b.Floors.Count,
            b.Floors.Sum(f => f.Rooms.Count),
            lifts);

    /// <summary>Basements first, then ground, then numbered floors in number order ("B1", "G", "2", "10").</summary>
    internal static int FloorOrder(string number) => number.ToUpperInvariant() switch
    {
        var n when n.StartsWith('B') && int.TryParse(n[1..], out var basement) => -basement,
        "G" => 0,
        var n when int.TryParse(n, out var level) => level,
        _ => 1000,
    };

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static object Snapshot(Building b) =>
        new { b.Id, b.Name, b.Address, b.AreaM2, b.BasementFloors, b.StairCount, b.YearInUse };
    internal static object Snapshot(Floor f) => new { f.Id, f.BuildingId, f.FloorNumber, f.PlanPath };
    internal static object Snapshot(Room r) => new { r.Id, r.FloorId, r.RoomNumber, Kind = r.Kind.ToString(), r.AreaM2 };
}
