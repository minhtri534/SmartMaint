using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SmartMaint.Api.Common.Models;
using SmartMaint.Api.Common.Security;
using SmartMaint.Api.Common.Storage;
using SmartMaint.Api.Data;
using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Buildings;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Entities.Core;
using SmartMaint.Api.Entities.Maintenance;
using SmartMaint.Api.Modules.Assets.Dtos;
using SmartMaint.Api.Modules.Audit;
using SmartMaint.Api.Modules.Cases;
using SmartMaint.Api.Modules.Facilities;

namespace SmartMaint.Api.Modules.Assets;

internal static class AssetSort
{
    /// <summary>The list's order; assets without a warranty date come last.</summary>
    public static IQueryable<Asset> SortedBy(this IQueryable<Asset> rows, string? sort) => sort switch
    {
        "name_asc" => rows.OrderBy(a => a.Name).ThenBy(a => a.Id),
        "name_desc" => rows.OrderByDescending(a => a.Name).ThenBy(a => a.Id),
        "warranty_asc" => rows.OrderBy(a => a.WarrantyEndDate == null).ThenBy(a => a.WarrantyEndDate).ThenBy(a => a.Name),
        "warranty_desc" => rows.OrderBy(a => a.WarrantyEndDate == null).ThenByDescending(a => a.WarrantyEndDate).ThenBy(a => a.Name),
        _ => rows.OrderBy(a => a.Room.Floor.Building.Name).ThenBy(a => a.Room.Floor.FloorNumber).ThenBy(a => a.Room.RoomNumber)
            .ThenBy(a => a.Name),
    };
}

internal sealed class AssetService(
    AppDbContext db,
    ICurrentUser currentUser,
    IBuildingScope scope,
    IAuditService audit,
    IFileStorage storage,
    TimeProvider clock) : IAssetService
{
    /// <summary>A case that is not finished yet (anything but closed, rejected, cancelled).</summary>
    internal static readonly CaseStatus[] FinishedStatuses = [CaseStatus.Closed, CaseStatus.Rejected, CaseStatus.Cancelled];

    // ----- reads ------------------------------------------------------------------------------------------------

    public async Task<PagedResult<AssetSummaryResponse>> ListAsync(AssetListQuery query, CancellationToken cancellationToken)
    {
        var rows = await VisibleAsync(cancellationToken);
        if (!query.IncludeRetired && query.Status != AssetListStatus.Retired) rows = rows.Where(a => a.RetiredAt == null);
        rows = query.Status switch
        {
            AssetListStatus.Retired => rows.Where(a => a.RetiredAt != null),
            AssetListStatus.OpenCase => rows.Where(a => a.RetiredAt == null
                && db.Cases.Any(c => c.AssetId == a.Id && !FinishedStatuses.Contains(c.Status))),
            AssetListStatus.InService => rows.Where(a => a.RetiredAt == null
                && !db.Cases.Any(c => c.AssetId == a.Id && !FinishedStatuses.Contains(c.Status))),
            _ => rows,
        };
        if (query.BuildingId is { } buildingId) rows = rows.Where(a => a.Room.Floor.BuildingId == buildingId);
        if (query.RoomId is { } roomId) rows = rows.Where(a => a.RoomId == roomId);
        if (query.CategoryId is { } categoryId) rows = rows.Where(a => a.Type.CategoryId == categoryId);
        if (query.TypeId is { } typeId) rows = rows.Where(a => a.TypeId == typeId);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            rows = rows.Where(a => a.Name.ToLower().Contains(term));
        }

        var total = await rows.CountAsync(cancellationToken);
        var page = await rows
            .SortedBy(query.Sort)
            .Skip(query.Skip).Take(query.PageSize)
            .ToListAsync(cancellationToken);

        var openCases = await OpenCaseCountsAsync(page.Select(a => a.Id).ToList(), cancellationToken);
        var items = page.Select(a => ToSummary(a, openCases.GetValueOrDefault(a.Id))).ToList();
        return new PagedResult<AssetSummaryResponse>(items, query.Page, query.PageSize, total);
    }

    public async Task<AssetDetailResponse> GetAsync(long id, CancellationToken cancellationToken)
    {
        var asset = await (await VisibleAsync(cancellationToken)).SingleOrDefaultAsync(a => a.Id == id, cancellationToken)
            ?? throw AssetErrors.NotFound();

        var cases = db.Cases.AsNoTracking().Where(c => c.AssetId == id);
        var caseCount = await cases.CountAsync(cancellationToken);
        var openCases = await cases.CountAsync(c => !FinishedStatuses.Contains(c.Status), cancellationToken);

        // BR-11: the Administrator never sees case content, only how many there are.
        IReadOnlyList<AssetCaseResponse>? history = null;
        if (currentUser.Role != UserRole.Admin)
        {
            // Audit 22/12: the asset may have moved here: a case of a building the caller does not look after has no title.
            var mine = await scope.GetBuildingIdsAsync(cancellationToken);
            history = (await cases
                    .OrderByDescending(c => c.SubmittedAt)
                    .Select(c => new { c.Id, c.Title, c.Status, c.SubmittedAt, c.ClosedAt, c.Room.Floor.BuildingId })
                    .ToListAsync(cancellationToken))
                .Select(c => new AssetCaseResponse(
                    c.Id, Case.CodeOf(c.Id), mine is null || mine.Contains(c.BuildingId) ? c.Title : null, c.Status, c.SubmittedAt, c.ClosedAt))
                .ToList();
        }

        // F1 page 3: how often it broke.
        var repairs = await AssetRepairStats.RepairsSinceAsync(db, id, clock.GetUtcNow() - AssetRepairStats.Window, cancellationToken);
        var frequent = repairs >= AssetRepairStats.FrequentFailureThreshold;

        var photoUrl = asset.PhotoPath is { } path
            ? (await storage.GetUrlsAsync([path], cancellationToken)).GetValueOrDefault(path)
            : null;
        var info = new AssetInfoResponse(
            asset.SerialNumber, asset.Model, asset.ProductionDate, asset.InstallDate, asset.PhotoPath, photoUrl,
            (asset.Specs ?? []).Select(s => new AssetSpecDto(s.Name, s.Value)).ToList(), asset.UpdatedAt);

        var summary = ToSummary(asset, openCases);
        var plans = currentUser.Role is UserRole.Staff or UserRole.Manager ? await PlansOfAsync(id, cancellationToken) : null;
        return new AssetDetailResponse(
            summary.Id, summary.Name, summary.TypeId, summary.TypeName, summary.CategoryName, summary.ManufacturerName,
            summary.Location, summary.WarrantyEndDate, summary.UnderWarranty, summary.HasCopyright, summary.RetiredAt,
            openCases, asset.ManufacturerId, asset.CreatedAt, caseCount, history,
            repairs, frequent, AllowedActions(), asset.Type.Tracking, asset.Quantity, info, plans);
    }

    /// <summary>Council 21/12: the plans the asset is on (archived and rejected ones left out), next due day first.</summary>
    private async Task<IReadOnlyList<AssetPlanResponse>> PlansOfAsync(long assetId, CancellationToken cancellationToken)
    {
        var rows = await db.MaintenanceWorkOrderAssets.AsNoTracking()
            .Where(r => r.AssetId == assetId
                        && r.WorkOrderDetail.Trigger.Status != TriggerStatus.Archived
                        && r.WorkOrderDetail.Trigger.Status != TriggerStatus.Rejected)
            .Include(r => r.WorkOrderDetail).ThenInclude(d => d.Trigger)
            .Include(r => r.Technician)
            .ToListAsync(cancellationToken);
        return rows
            .Select(r =>
            {
                var trigger = r.WorkOrderDetail;
                var running = trigger.Trigger.Status is TriggerStatus.Active or TriggerStatus.Paused;
                return new AssetPlanResponse(
                    trigger.TriggerId, trigger.Trigger.Name, trigger.Trigger.Status, trigger.Frequency, trigger.FrequencyType,
                    running ? Modules.Maintenance.MaintenanceSchedule.NextDue(r, trigger) : null,
                    r.Technician?.FullName, r.AutoAdded);
            })
            .OrderBy(p => p.NextDueDate ?? DateOnly.MaxValue).ThenBy(p => p.PlanId)
            .ToList();
    }

    public async Task<QrTargetResponse> GetQrTargetAsync(long id, CancellationToken cancellationToken)
    {
        var asset = await WithRefs(db.Assets.AsNoTracking()).SingleOrDefaultAsync(a => a.Id == id, cancellationToken)
            ?? throw AssetErrors.NotFound();

        // Meeting note 18/11: a customer may report any asset in service, wherever it is.
        var canReport = currentUser.Role == UserRole.Customer && !asset.IsRetired;

        var buildingIds = await scope.GetBuildingIdsAsync(cancellationToken);
        var canOpen = currentUser.Role is UserRole.Admin or UserRole.Staff or UserRole.Manager
                      && (buildingIds is null || buildingIds.Contains(asset.Room.Floor.BuildingId));

        return new QrTargetResponse(asset.Id, asset.Name, asset.TypeId, ToLocation(asset.Room), asset.IsRetired, canReport, canOpen);
    }

    // ----- writes (Administrator) -------------------------------------------------------------------------------

    public async Task<AssetDetailResponse> CreateAsync(AssetRequest request, CancellationToken cancellationToken)
    {
        await EnsureReferencesAsync(request, null, cancellationToken);
        var asset = new Asset();
        Apply(asset, request);
        db.Assets.Add(asset);
        await db.SaveChangesAsync(cancellationToken);

        audit.Record(AuditTarget.Asset, asset.Id, AuditOperation.Create, null, Snapshot(asset));
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(asset.Id, cancellationToken);
    }

    public async Task<AssetDetailResponse> UpdateAsync(long id, AssetRequest request, CancellationToken cancellationToken)
    {
        var asset = await db.Assets.SingleOrDefaultAsync(a => a.Id == id, cancellationToken) ?? throw AssetErrors.NotFound();
        await EnsureReferencesAsync(request, id, cancellationToken);
        // Every asset of a trigger is of the trigger's type. An archived plan is history: it does not hold the asset back.
        if (request.TypeId != asset.TypeId && await db.MaintenanceWorkOrderAssets.AnyAsync(
                a => a.AssetId == id && a.WorkOrderDetail.Trigger.Status != TriggerStatus.Archived, cancellationToken))
        {
            throw AssetErrors.TypeInPlan();
        }

        var hasOpenCase = await db.Cases.AnyAsync(c => c.AssetId == id && !FinishedStatuses.Contains(c.Status), cancellationToken);
        if (OpenCaseRule.Check(hasOpenCase, asset, request.RoomId, request.TypeId, request.Quantity) is { } refused)
        {
            throw refused;
        }

        var before = Snapshot(asset);
        Apply(asset, request);
        audit.Record(AuditTarget.Asset, id, AuditOperation.Update, before, Snapshot(asset));
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task<AssetDetailResponse> RetireAsync(long id, CancellationToken cancellationToken)
    {
        var asset = await db.Assets.SingleOrDefaultAsync(a => a.Id == id, cancellationToken) ?? throw AssetErrors.NotFound();
        if (asset.IsRetired)
        {
            throw AssetErrors.ActionNotAllowed();
        }

        var open = await db.Cases.CountAsync(c => c.AssetId == id && !FinishedStatuses.Contains(c.Status), cancellationToken);
        if (open > 0)
        {
            throw AssetErrors.OpenCases(open);
        }

        var before = Snapshot(asset);
        asset.RetiredAt = clock.GetUtcNow();
        audit.Record(AuditTarget.Asset, id, AuditOperation.Retire, before, Snapshot(asset));
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task DeleteAsync(long id, CancellationToken cancellationToken)
    {
        var asset = await db.Assets.SingleOrDefaultAsync(a => a.Id == id, cancellationToken) ?? throw AssetErrors.NotFound();
        if (await db.Cases.AnyAsync(c => c.AssetId == id, cancellationToken))
        {
            throw AssetErrors.HasHistory();
        }

        if (await db.MaintenanceWorkOrderAssets.AnyAsync(a => a.AssetId == id, cancellationToken))
        {
            throw AssetErrors.InPlan();
        }

        db.Assets.Remove(asset);
        audit.Record(AuditTarget.Asset, id, AuditOperation.Delete, Snapshot(asset), null);
        await db.SaveChangesAsync(cancellationToken);
    }

    // ----- helpers ----------------------------------------------------------------------------------------------

    private async Task<IQueryable<Asset>> VisibleAsync(CancellationToken cancellationToken)
    {
        var buildingIds = await scope.GetBuildingIdsAsync(cancellationToken);
        return WithRefs(db.Assets.AsNoTracking())
            .Where(a => buildingIds == null || buildingIds.Contains(a.Room.Floor.BuildingId));
    }

    private static IQueryable<Asset> WithRefs(IQueryable<Asset> query) => query
        .Include(a => a.Room).ThenInclude(r => r.Floor).ThenInclude(f => f.Building)
        .Include(a => a.Type).ThenInclude(t => t.Category)
        .Include(a => a.Manufacturer);

    private async Task<Dictionary<long, int>> OpenCaseCountsAsync(List<long> assetIds, CancellationToken cancellationToken) =>
        await db.Cases.AsNoTracking()
            .Where(c => c.AssetId != null && assetIds.Contains(c.AssetId.Value) && !FinishedStatuses.Contains(c.Status))
            .GroupBy(c => c.AssetId!.Value)
            .Select(g => new { AssetId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.AssetId, x => x.Count, cancellationToken);

    private async Task EnsureReferencesAsync(AssetRequest request, long? exceptId, CancellationToken cancellationToken)
    {
        if (!await db.Rooms.AnyAsync(r => r.Id == request.RoomId && r.DeletedAt == null, cancellationToken)) throw AssetErrors.UnknownRoom();
        var type = await db.AssetTypes.AsNoTracking().SingleOrDefaultAsync(t => t.Id == request.TypeId, cancellationToken)
            ?? throw AssetErrors.UnknownType();
        // Council 21/12: an item is one thing with its own code; only a lot has a quantity.
        if (type.Tracking == AssetTracking.Item && request.Quantity != 1) throw AssetErrors.ItemQuantity();
        if (request.PhotoPath is { } photo && !AssetPhotos.IsStoredPath(photo)) throw AssetErrors.UnknownPhoto();
        if (request.ManufacturerId is { } makerId && !await db.Manufacturers.AnyAsync(m => m.Id == makerId, cancellationToken))
            throw AssetErrors.UnknownManufacturer();

        var name = request.Name.Trim().ToLower();
        if (await db.Assets.AnyAsync(a => a.RoomId == request.RoomId && a.Name.ToLower() == name && a.RetiredAt == null && a.Id != exceptId, cancellationToken))
            throw AssetErrors.NameTaken();
    }

    internal static void Apply(Asset asset, AssetRequest request)
    {
        asset.Name = request.Name.Trim();
        asset.RoomId = request.RoomId;
        asset.TypeId = request.TypeId;
        asset.ManufacturerId = request.ManufacturerId;
        asset.HasCopyright = request.HasCopyright;
        asset.WarrantyEndDate = request.WarrantyEndDate;
        asset.Quantity = request.Quantity;
        asset.SerialNumber = Blank(request.SerialNumber);
        asset.Model = Blank(request.Model);
        asset.ProductionDate = request.ProductionDate;
        asset.InstallDate = request.InstallDate;
        asset.PhotoPath = Blank(request.PhotoPath);
        asset.Specs = (request.Specs ?? [])
            .Where(s => !string.IsNullOrWhiteSpace(s.Name))
            .Select(s => new AssetSpec { Name = s.Name.Trim(), Value = s.Value.Trim() })
            .ToList();
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>
    /// Meeting note 18/11: nobody changes an asset directly any more. The staff of its building put it in a change list,
    /// a manager approves it (the change list service then calls Update / Retire / Delete above).
    /// </summary>
    private IReadOnlyList<AssetAction> AllowedActions() =>
        currentUser.Role == UserRole.Staff ? [AssetAction.ProposeChange] : [];

    private AssetSummaryResponse ToSummary(Asset a, int openCases)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        return new AssetSummaryResponse(
            a.Id, a.Name, a.TypeId, a.Type.Name, a.Type.Category.CategoryName, a.Manufacturer?.Name, ToLocation(a.Room),
            a.WarrantyEndDate, a.WarrantyEndDate >= today, a.HasCopyright, a.RetiredAt, openCases, a.Type.Tracking, a.Quantity,
            // The list sends the details too (the tree's Edit starts from them); only the detail signs a photo URL.
            new AssetInfoResponse(a.SerialNumber, a.Model, a.ProductionDate, a.InstallDate, a.PhotoPath, null,
                (a.Specs ?? []).Select(s => new AssetSpecDto(s.Name, s.Value)).ToList(), a.UpdatedAt));
    }

    private static AssetLocationResponse ToLocation(Room r) =>
        new(r.Floor.BuildingId, r.Floor.Building.Name, r.Floor.DisplayName, r.Id, r.RoomNumber, r.FloorId, r.Kind);

    internal static object Snapshot(Asset a) =>
        new
        {
            a.Id, a.Name, a.RoomId, a.TypeId, a.ManufacturerId, a.HasCopyright, a.WarrantyEndDate, a.RetiredAt, a.Quantity,
            a.SerialNumber, a.Model, a.ProductionDate, a.InstallDate, a.PhotoPath,
            Specs = (a.Specs ?? []).Select(s => $"{s.Name}: {s.Value}").ToList(),
        };
}

/// <summary>
/// Council 21/12: where asset photos and floor plans (23/12) are stored, and how an image sent by the web becomes a path.
/// </summary>
public static class AssetPhotos
{
    public const string Folder = "assets";
    public const string PlanFolder = "floor-plans";

    /// <summary>The exact shape IFileStorage.SaveAsync gives a photo: &lt;folder&gt;/yyyy/MM/&lt;32 hex&gt;.jpg|png|webp.</summary>
    private static readonly Regex StoredPath = new(
        @"^(assets|floor-plans)/\d{4}/\d{2}/[0-9a-f]{32}\.(jpg|png|webp)$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));

    /// <summary>True for a path saved in that folder; "..", other folders and other shapes are refused.</summary>
    public static bool IsStoredPath(string path, string folder = Folder) =>
        StoredPath.IsMatch(path) && path.StartsWith(folder + "/", StringComparison.Ordinal);

    /// <summary>
    /// A data URL is saved and its new path returned. A stored path is kept only when it is one this line may already
    /// hold (<paramref name="known"/>: the list's own saved photos and the current photos of the assets it edits), so a
    /// line cannot point at another module's files or another asset's photo. Anything else is refused.
    /// </summary>
    public static async Task<string?> ResolveAsync(
        IFileStorage storage, string? photo, IReadOnlySet<string> known, CancellationToken cancellationToken,
        string folder = Folder)
    {
        if (string.IsNullOrWhiteSpace(photo)) return null;
        if (IsStoredPath(photo, folder)) return known.Contains(photo) ? photo : throw AssetErrors.UnknownPhoto();
        if (DataUrl.TryParseImage(photo, out var file)) return await storage.SaveAsync(folder, file, cancellationToken);
        throw AssetErrors.UnknownPhoto();
    }
}
