using SmartMaint.Api.Entities.Buildings;

namespace SmartMaint.Api.Modules.Facilities.Dtos;

// AST-01 Facility tree. Names match frontend/src/features/facilities/types.ts.

public sealed record RoomNodeResponse(long Id, string RoomNumber, int AssetCount, RoomKind Kind = RoomKind.Leased, int OpenCases = 0,
    decimal? AreaM2 = null);

/// <summary>
/// Name = "Floor 5" (display), FloorNumber = "5" (ERD: Floors.FloorNumber). PlanPath: the floor plan image, null = none; it
/// is sent back unchanged to keep it, GET /api/facilities/floors/{id}/plan gives its URL.
/// </summary>
public sealed record FloorNodeResponse(
    long Id, string FloorNumber, string Name, IReadOnlyList<RoomNodeResponse> Rooms, string? PlanPath = null);

/// <summary>Team note 23/12: the floor plan image of a floor (Url signed for an hour), null when the floor has none.</summary>
public sealed record FloorPlanResponse(long FloorId, string FloorName, string BuildingName, string? Url);

/// <summary>
/// Council 21/12: the specs the staff type in (area, basements, stairs, year in use) and the counts the system makes
/// (floors, rooms, lifts = assets in service whose category code is LIFT).
/// </summary>
public sealed record BuildingNodeResponse(
    long Id,
    string Name,
    string? Address,
    IReadOnlyList<FloorNodeResponse> Floors,
    decimal? AreaM2 = null,
    int? BasementFloors = null,
    int? StairCount = null,
    int? YearInUse = null,
    int FloorCount = 0,
    int RoomCount = 0,
    int LiftCount = 0);

/// <summary>ERD: Buildings(Name, Address).</summary>
public sealed record BuildingRequest(
    string Name, string? Address, decimal? AreaM2 = null, int? BasementFloors = null, int? StairCount = null,
    int? YearInUse = null);

/// <summary>ERD: Floors(FloorNumber, Building). The building of a floor never changes.</summary>
public sealed record FloorRequest(long BuildingId, string FloorNumber, string? PlanPath = null);

/// <summary>ERD: Rooms(RoomNumber, Floor). The floor of a room never changes.</summary>
public sealed record RoomRequest(long FloorId, string RoomNumber, RoomKind Kind = RoomKind.Leased, decimal? AreaM2 = null);
