using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Buildings;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Modules.AssetChanges;
using SmartMaint.Api.Modules.AssetChanges.Dtos;
using SmartMaint.Api.Modules.Assets;
using SmartMaint.Api.Modules.Assets.Dtos;
using SmartMaint.Api.Modules.Assets.Validators;
using SmartMaint.Api.Modules.CatalogAdmin;
using SmartMaint.Api.Modules.CatalogAdmin.Dtos;
using SmartMaint.Api.Modules.Facilities;
using SmartMaint.Api.Modules.Facilities.Dtos;
using SmartMaint.Api.Modules.Notifications;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Facilities;

/// <summary>
/// Council 21/12: building specs and counts, room kinds (assets outside leased rooms), assets tracked one by one or as
/// lots, and the asset's own details (serial, model, production date, install date, photo, specs).
/// </summary>
public sealed class AssetDetailTests : F1TestBase
{
    private readonly Manager _manager;
    private readonly FakeFileStorage _storage = new();

    public AssetDetailTests()
    {
        _manager = new Manager("manager", "Manager A", "hash", false);
        Db.Accounts.Add(_manager);
        Db.SaveChanges();
        Db.ManagerBuildingAssignments.Add(new ManagerBuildingAssignment { ManagerId = _manager.Id, BuildingId = TowerA.Id });
        Db.SaveChanges();
    }

    private AssetService Assets => new(Db, Me, Scope, Audit, _storage, Clock);
    private FacilityService Facilities => new(Db, Scope, Audit, Clock, Me, _storage);

    private AssetChangeService Changes => new(
        Db, Me, Scope, Assets, Facilities, new NotificationService(Db, Me, Clock), Audit, _storage, PlanAutoAdd, Clock);

    private static ChangeItemRequest Line(AssetChangeKind kind, string key) =>
        new(kind, key, null, null, null, null, null, null, null, null, null, null, null);

    private AssetType Lights()
    {
        var elec = new AssetCategory { Code = "ELEC", CategoryName = "Electrical" };
        var lights = new AssetType { Category = elec, Code = "LIGHT", Name = "Ceiling light", Tracking = AssetTracking.Bulk };
        Db.AddRange(elec, lights);
        Db.SaveChanges();
        return lights;
    }

    private async Task<ChangeListDetailResponse> ApprovedAsync(params ChangeItemRequest[] items)
    {
        As(Staff);
        var list = await Changes.CreateAsync(new ChangeListRequest("Fit-out", null, items), default);
        await Changes.SubmitAsync(list.Id, default);
        As(_manager);
        return await Changes.ApproveAsync(list.Id, default);
    }

    private static AssetRequest Valid() => new("AC 501 B", 1, 1, null, false, null);

    // ----- building specs and counts -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Tree_BuildingWithSpecsAndLifts_ShowsSpecsAndCountsFloorsRoomsAndLifts()
    {
        var liftCategory = new AssetCategory { Code = FacilityService.LiftCategory, CategoryName = "Elevators" };
        var lift = new AssetType { Category = liftCategory, Code = "ELEVATOR", Name = "Passenger elevator" };
        Db.AddRange(liftCategory, lift,
            new Asset { Room = Corridor, Type = lift, Name = "Lift 1" },
            new Asset { Room = Corridor, Type = lift, Name = "Lift 2" },
            new Asset { Room = Corridor, Type = lift, Name = "Lift 3", RetiredAt = Clock.Now });
        await Db.SaveChangesAsync();

        await Facilities.UpdateBuildingAsync(TowerA.Id, new BuildingRequest("Tower A", null, 12500.5m, 2, 3, 2015), default);
        var tower = (await Facilities.GetTreeAsync(default)).Single(b => b.Id == TowerA.Id);

        Assert.Equal((12500.5m, 2, 3, 2015), (tower.AreaM2!.Value, tower.BasementFloors!.Value, tower.StairCount!.Value, tower.YearInUse!.Value));
        Assert.Equal((1, 2, 2), (tower.FloorCount, tower.RoomCount, tower.LiftCount)); // the retired lift is not counted
    }

    [Theory]
    [Trait(TestType.Key, TestType.Boundary)]
    [InlineData(1, 0, 0, 1900, true)]
    [InlineData(1_000_000, 10, 50, 2026, true)]
    [InlineData(0.5, 0, 0, 2000, false)]
    [InlineData(100, 11, 0, 2000, false)]
    [InlineData(100, 0, 51, 2000, false)]
    [InlineData(100, 0, 0, 1899, false)]
    public void BuildingValidator_SpecsAtTheEdges_AcceptsOnlyTheRange(double area, int basements, int stairs, int year, bool valid)
    {
        var request = new BuildingRequest("Tower A", null, (decimal)area, basements, stairs, year);

        Assert.Equal(valid, new SmartMaint.Api.Modules.Facilities.Validators.BuildingRequestValidator().Validate(request).IsValid);
    }

    // ----- room kinds -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Approve_TechnicalRoomWithAPump_PutsTheAssetOutsideTheLeasedRooms()
    {
        var approved = await ApprovedAsync(
            Line(AssetChangeKind.AddRoom, "n1") with { FloorId = Floor5.Id, Name = "Pump room", RoomKind = RoomKind.Technical },
            Line(AssetChangeKind.AddAsset, "n2") with { ParentKey = "n1", Name = "Booster pump", TypeId = SplitAc.Id });

        var room = Db.Rooms.Single(r => r.RoomNumber == "Pump room");
        Assert.Equal(RoomKind.Technical, room.Kind);
        Assert.Equal(RoomKind.Technical, (await Assets.GetAsync(Db.Assets.Single(a => a.Name == "Booster pump").Id, default)).Location.RoomKind);
        Assert.Equal(AssetChangeListStatus.Approved, approved.Status);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Approve_RenameRoomWithoutAKind_KeepsItsKind()
    {
        Corridor.Kind = RoomKind.Common;
        await Db.SaveChangesAsync();

        await ApprovedAsync(Line(AssetChangeKind.RenameRoom, "n1") with { RoomId = Corridor.Id, Name = "Corridor 5A" });

        Assert.Equal(RoomKind.Common, Db.Rooms.Single(r => r.Id == Corridor.Id).Kind);
    }

    // ----- items and lots -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Create_LotOfFortyLights_KeepsTheQuantity()
    {
        var lights = Lights();

        var lot = await Assets.CreateAsync(new AssetRequest("Corridor lights", Corridor.Id, lights.Id, null, false, null, 40), default);

        Assert.Equal((AssetTracking.Bulk, 40), (lot.Tracking, lot.Quantity));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Create_ItemTypeWithAQuantity_IsRefused()
    {
        var code = await ErrorCodeAsync(() =>
            Assets.CreateAsync(new AssetRequest("Two ACs", Room501.Id, SplitAc.Id, null, false, null, 2), default));

        Assert.Equal("asset.item_quantity", code);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Submit_ItemTypeWithAQuantity_NamesTheLine()
    {
        As(Staff);
        var list = await Changes.CreateAsync(new ChangeListRequest("Fit-out", null,
            [Line(AssetChangeKind.AddAsset, "n1") with { RoomId = Room501.Id, Name = "AC 501 B", TypeId = SplitAc.Id, Quantity = 3 }]), default);

        Assert.Contains("one by one", Assert.Single(list.Items).Problem);
    }

    [Theory]
    [Trait(TestType.Key, TestType.Boundary)]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(100_000, true)]
    [InlineData(100_001, false)]
    public void AssetValidator_Quantity_AcceptsOneToOneHundredThousand(int quantity, bool valid) =>
        Assert.Equal(valid, new AssetRequestValidator().Validate(Valid() with { Quantity = quantity }).IsValid);

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task SaveAssetType_LotsBackToItems_IsRefusedWhileALotHoldsMany()
    {
        var lights = Lights();
        Db.Assets.Add(new Asset { RoomId = Corridor.Id, TypeId = lights.Id, Name = "Corridor lights", Quantity = 40 });
        await Db.SaveChangesAsync();
        var catalog = new CatalogAdminService(Db, Audit, Clock);

        var code = await ErrorCodeAsync(() => catalog.SaveAssetTypeAsync(lights.Id,
            new AssetTypeRequest(lights.CategoryId, "LIGHT", "Ceiling light", null, AssetTracking.Item), default));

        Assert.Equal("catalog.tracking_has_lots", code);
    }

    // ----- asset details -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Approve_AssetWithDetailsAndAPhoto_StoresThemOnTheAsset()
    {
        await ApprovedAsync(Line(AssetChangeKind.AddAsset, "n1") with
        {
            RoomId = Room501.Id, Name = "AC 501 B", TypeId = SplitAc.Id, SerialNumber = " SN-123 ", Model = "FTKC50",
            ProductionDate = new DateOnly(2023, 5, 12), InstallDate = new DateOnly(2024, 3, 1), Photo = "data:image/jpeg;base64,/9j/4AAQ",
            Specs = [new AssetSpecDto("Capacity", "18,000 BTU"), new AssetSpecDto("Power", "1.5 kW")],
        });

        var detail = await Assets.GetAsync(Db.Assets.Single(a => a.Name == "AC 501 B").Id, default);
        Assert.Equal(("SN-123", "FTKC50", new DateOnly(2023, 5, 12)), (detail.Info!.SerialNumber!, detail.Info!.Model!, detail.Info!.ProductionDate!.Value));
        Assert.StartsWith("assets/", detail.Info!.PhotoPath);
        Assert.Equal($"https://files.test/{detail.Info!.PhotoPath}", detail.Info!.PhotoUrl);
        Assert.Equal(["Capacity", "Power"], detail.Info!.Specs.Select(s => s.Name));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Create_ListPointingAtAnotherModulesFile_IsRefused()
    {
        As(Staff);

        var code = await ErrorCodeAsync(() => Changes.CreateAsync(new ChangeListRequest("Fit-out", null,
            [Line(AssetChangeKind.AddAsset, "n1") with { RoomId = Room501.Id, Name = "AC", TypeId = SplitAc.Id, Photo = "cases/1.jpg" }]), default));

        Assert.Equal("asset.unknown_photo", code);
    }

    [Theory]
    [Trait(TestType.Key, TestType.Abnormal)]
    [InlineData("assets/../cases/2026/12/0123456789abcdef0123456789abcdef.jpg")]
    [InlineData("assets/../cases/x.jpg")]
    [InlineData("assets\\2026\\12\\0123456789abcdef0123456789abcdef.jpg")]
    [InlineData("assets/2026/12/0123456789abcdef0123456789abcdef.jpg")] // well shaped, but not this list's or asset's photo
    public async Task Create_ListWithAPhotoPathItDoesNotOwn_IsRefused(string photo)
    {
        As(Staff);

        var code = await ErrorCodeAsync(() => Changes.CreateAsync(new ChangeListRequest("Fit-out", null,
            [Line(AssetChangeKind.AddAsset, "n1") with { RoomId = Room501.Id, Name = "AC", TypeId = SplitAc.Id, Photo = photo }]), default));

        Assert.Equal("asset.unknown_photo", code);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Update_DraftSendingItsSavedPhotoPath_KeepsItWithoutANewUpload()
    {
        As(Staff);
        var line = Line(AssetChangeKind.AddAsset, "n1") with
        {
            RoomId = Room501.Id, Name = "AC", TypeId = SplitAc.Id, Photo = "data:image/jpeg;base64,/9j/4AAQ",
        };
        var draft = await Changes.CreateAsync(new ChangeListRequest("Fit-out", null, [line]), default);
        var saved = draft.Items.Single().Photo!;

        var again = await Changes.UpdateAsync(draft.Id, new ChangeListRequest("Fit-out", null, [line with { Photo = saved }]), default);

        Assert.Equal(saved, again.Items.Single().Photo);
        Assert.Single(_storage.Files);
    }

    [Theory]
    [Trait(TestType.Key, TestType.Boundary)]
    [InlineData(22, true)]  // 23:30 UTC on the 21st is 06:30 on the 22nd in Vietnam: today
    [InlineData(23, false)] // tomorrow in Vietnam
    public void AssetRules_InstallDateEarlyMorningInVietnam_UsesTheVietnamDate(int day, bool valid) =>
        Assert.Equal(valid, AssetRules.ValidInstallDateAt(new DateOnly(2026, 12, day),
            new DateTimeOffset(2026, 12, 21, 23, 30, 0, TimeSpan.Zero)));

    [Theory]
    [Trait(TestType.Key, TestType.Boundary)]
    [InlineData(2027, true)] // 23:30 UTC on 31/12 is already 1 January in Vietnam
    [InlineData(2028, false)]
    public void YearRules_NewYearMorningInVietnam_AcceptTheNewYear(int year, bool valid)
    {
        var now = new DateTimeOffset(2026, 12, 31, 23, 30, 0, TimeSpan.Zero);

        Assert.Equal(valid, AssetRules.ValidProductionDateAt(new DateOnly(year, 1, 1), now));
        Assert.Equal(valid, SmartMaint.Api.Modules.Facilities.Validators.FacilityRules.ValidYearInUseAt(year, now));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public void AssetValidator_InstalledBeforeItsProductionDate_IsRefused() =>
        Assert.False(new AssetRequestValidator().Validate(Valid() with { ProductionDate = new DateOnly(2024, 1, 2), InstallDate = new DateOnly(2024, 1, 1) }).IsValid);

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public void AssetValidator_InstalledOnItsProductionDate_IsAccepted() =>
        Assert.True(new AssetRequestValidator().Validate(Valid() with { ProductionDate = new DateOnly(2024, 1, 1), InstallDate = new DateOnly(2024, 1, 1) }).IsValid);

    [Theory]
    [Trait(TestType.Key, TestType.Boundary)]
    [InlineData(20, true)]
    [InlineData(21, false)]
    public void AssetValidator_SpecRows_AtMostTwenty(int rows, bool valid)
    {
        var specs = Enumerable.Range(1, rows).Select(i => new AssetSpecDto($"Spec {i}", "x")).ToList();

        Assert.Equal(valid, new AssetRequestValidator().Validate(Valid() with { Specs = specs }).IsValid);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public void AssetValidator_SpecWithoutAValue_IsRefused() =>
        Assert.False(new AssetRequestValidator().Validate(Valid() with { Specs = [new AssetSpecDto("Capacity", " ")] }).IsValid);

    // ----- open cases on the tree (red dot, look E) -----------------------------------------------------------------

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Tree_counts_the_open_cases_of_a_room()
    {
        Db.Cases.Add(new Case { Title = "AC broken", AssetId = Ac501.Id, RoomId = Room501.Id, Status = CaseStatus.InProgress, SubmittedAt = Clock.Now });
        await Db.SaveChangesAsync();

        var rooms = (await Facilities.GetTreeAsync(default)).SelectMany(b => b.Floors).SelectMany(f => f.Rooms).ToList();

        Assert.Equal(1, rooms.Single(r => r.Id == Room501.Id).OpenCases);
        Assert.Equal(0, rooms.Single(r => r.Id == Corridor.Id).OpenCases);
    }

    [Theory]
    [Trait(TestType.Key, TestType.Abnormal)]
    [InlineData(CaseStatus.Closed)]
    [InlineData(CaseStatus.Rejected)]
    [InlineData(CaseStatus.Cancelled)]
    public async Task Tree_leaves_out_finished_cases(CaseStatus status)
    {
        Db.Cases.Add(new Case { Title = "AC broken", AssetId = Ac501.Id, RoomId = Room501.Id, Status = status, SubmittedAt = Clock.Now });
        await Db.SaveChangesAsync();

        var rooms = (await Facilities.GetTreeAsync(default)).SelectMany(b => b.Floors).SelectMany(f => f.Rooms);

        Assert.Equal(0, rooms.Single(r => r.Id == Room501.Id).OpenCases);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Tree_counts_a_case_just_submitted_as_open()
    {
        Db.Cases.Add(new Case { Title = "AC broken", AssetId = Ac501.Id, RoomId = Room501.Id, Status = CaseStatus.Pending, SubmittedAt = Clock.Now });
        await Db.SaveChangesAsync();

        var rooms = (await Facilities.GetTreeAsync(default)).SelectMany(b => b.Floors).SelectMany(f => f.Rooms);

        Assert.Equal(1, rooms.Single(r => r.Id == Room501.Id).OpenCases);
    }
}
