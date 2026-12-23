using SmartMaint.Api.Common.Storage;
using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Buildings;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Entities.Maintenance;
using SmartMaint.Api.Modules.AssetChanges;
using SmartMaint.Api.Modules.AssetChanges.Dtos;
using SmartMaint.Api.Modules.Assets;
using SmartMaint.Api.Modules.Facilities;
using SmartMaint.Api.Modules.Notifications;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Facilities;

/// <summary>Audit 22/12: the F1 world where Staff and the manager look after both buildings (an asset can move between them).</summary>
public abstract class SetupRequestTestBase : F1TestBase
{
    protected readonly Manager Manager;
    private readonly FakeFileStorage _files = new();

    protected SetupRequestTestBase()
    {
        Manager = new Manager("manager", "Manager A", "hash", false);
        Db.Accounts.Add(Manager);
        Db.SaveChanges();
        Db.ManagerBuildingAssignments.AddRange(
            new ManagerBuildingAssignment { ManagerId = Manager.Id, BuildingId = TowerA.Id },
            new ManagerBuildingAssignment { ManagerId = Manager.Id, BuildingId = OfficeB.Id });
        Db.StaffBuildingAssignments.Add(new StaffBuildingAssignment { StaffId = Staff.Id, BuildingId = OfficeB.Id });
        Db.SaveChanges();
    }

    internal AssetService Assets => new(Db, Me, Scope, Audit, _files, Clock);

    internal AssetChangeService Sut => With(_files);

    internal AssetChangeService With(IFileStorage storage) => new(
        Db, Me, Scope, Assets, new FacilityService(Db, Scope, Audit, Clock, Me, _files),
        new NotificationService(Db, Me, Clock), Audit, storage, PlanAutoAdd, Clock);

    protected static ChangeItemRequest Line(AssetChangeKind kind, string key) =>
        new(kind, key, null, null, null, null, null, null, null, null, null, null, null);

    protected static ChangeListRequest List(params ChangeItemRequest[] items) => new("Changes", null, items);

    /// <summary>The 501 AC as it is now, to change one thing of.</summary>
    protected ChangeItemRequest EditAc(string key = "n1") => Line(AssetChangeKind.EditAsset, key) with
    {
        AssetId = Ac501.Id, RoomId = Ac501.RoomId, Name = Ac501.Name, TypeId = Ac501.TypeId, ManufacturerId = Daikin.Id,
        Quantity = Ac501.Quantity,
    };

    protected async Task<ChangeListDetailResponse> DraftAsync(params ChangeItemRequest[] items)
    {
        As(Staff);
        return await Sut.CreateAsync(List(items), default);
    }

    /// <summary>Written and sent by Staff; the manager is signed in afterwards.</summary>
    protected async Task<long> SentAsync(params ChangeItemRequest[] items)
    {
        var id = (await DraftAsync(items)).Id;
        await Sut.SubmitAsync(id, default);
        As(Manager);
        return id;
    }

    protected async Task<Case> OpenCaseAsync(string title = "AC broken", CaseStatus status = CaseStatus.InProgress, int? affected = null)
    {
        var c = new Case
        {
            Title = title, AssetId = Ac501.Id, RoomId = Ac501.RoomId, Status = status, SubmittedAt = Clock.Now, AffectedQuantity = affected,
        };
        Db.Cases.Add(c);
        await Db.SaveChangesAsync();
        return c;
    }

    protected async Task<MaintenanceTrigger> PlanAsync(string name, params Asset[] assets)
    {
        var plan = new MaintenanceTrigger
        {
            Name = name, StaffId = StaffB.Id, Status = TriggerStatus.Active,
            Details = [new MaintenanceWorkOrderDetail
            {
                AssetTypeId = SplitAc.Id,
                Assets = assets.Select(a => new MaintenanceWorkOrderAsset { AssetId = a.Id, StartTime = new DateOnly(2026, 12, 10) }).ToList(),
            }],
        };
        Db.MaintenanceTriggers.Add(plan);
        await Db.SaveChangesAsync();
        return plan;
    }

    protected async Task<Asset> SecondAcAsync()
    {
        var asset = new Asset { RoomId = Corridor.Id, TypeId = SplitAc.Id, Name = "AC corridor" };
        Db.Assets.Add(asset);
        await Db.SaveChangesAsync();
        return asset;
    }
}
