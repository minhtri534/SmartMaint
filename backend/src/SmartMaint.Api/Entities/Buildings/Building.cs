namespace SmartMaint.Api.Entities.Buildings;

// F1 (Huy): building structure and assets. Tables and columns follow the ERD; NOT IN ERD v5 columns are listed in
// docs/database/ERD_v5_Thay_Doi_Khi_Code.md.

/// <summary>ERD: Buildings(ID, Address, Name). Scope is leased office buildings only (E1).</summary>
public class Building : AuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Address { get; set; }
    public List<Floor> Floors { get; set; } = [];

    // NOT IN ERD v5 (council 21/12): the building's own specs. Floors, rooms and lifts are counted, not typed in.

    /// <summary>Gross floor area in square metres.</summary>
    public decimal? AreaM2 { get; set; }

    public int? BasementFloors { get; set; }
    public int? StairCount { get; set; }

    /// <summary>The year the building was put in use.</summary>
    public int? YearInUse { get; set; }

    /// <summary>
    /// NOT IN ERD v5 (meeting note 18/11): deleting it through an approved change list only marks it; it leaves every
    /// list and pick list, its history stays.
    /// </summary>
    public DateTimeOffset? DeletedAt { get; set; }
}

/// <summary>ERD: Floors(ID, FloorNumber, Building).</summary>
public class Floor : AuditableEntity
{
    public long BuildingId { get; set; }
    public Building Building { get; set; } = null!;

    /// <summary>Text, because floors are named "G", "B1", "5", "12A".</summary>
    public string FloorNumber { get; set; } = string.Empty;

    public List<Room> Rooms { get; set; } = [];

    /// <summary>
    /// NOT IN ERD v5 (team note 23/12): storage path of the floor plan image the staff uploaded
    /// ("floor-plans/2026/12/….jpg"). Read by staff, managers and technicians, never by customers.
    /// </summary>
    public string? PlanPath { get; set; }

    /// <summary>
    /// NOT IN ERD v5 (meeting note 18/11): deleting it through an approved change list only marks it; it leaves every
    /// list and pick list, its history stays.
    /// </summary>
    public DateTimeOffset? DeletedAt { get; set; }

    public string DisplayName => $"Floor {FloorNumber}";
}

/// <summary>
/// NOT IN ERD v5 (council 21/12): what a room is. Assets outside a leased room (corridor lights, lifts, pumps) sit in a
/// common area or a technical room of the floor, so every asset still has a place to report from.
/// </summary>
public enum RoomKind
{
    /// <summary>A room rented to a customer ("501").</summary>
    Leased,

    /// <summary>A shared space: lobby, corridor, restroom.</summary>
    Common,

    /// <summary>A plant room, basement, roof, lift shaft: staff and technicians only.</summary>
    Technical,
}

/// <summary>ERD: Rooms(ID, RoomNumber, Floor).</summary>
public class Room : AuditableEntity
{
    public long FloorId { get; set; }
    public Floor Floor { get; set; } = null!;

    /// <summary>NOT IN ERD v5 (council 21/12).</summary>
    public RoomKind Kind { get; set; } = RoomKind.Leased;

    /// <summary>"501" for a leased room, a short name for a common area ("Lobby", "Restroom G").</summary>
    public string RoomNumber { get; set; } = string.Empty;

    /// <summary>NOT IN ERD v5 (team note 23/12): floor area in square metres, typed by the staff.</summary>
    public decimal? AreaM2 { get; set; }

    /// <summary>
    /// NOT IN ERD v5 (meeting note 18/11): deleting it through an approved change list only marks it; it leaves every
    /// list and pick list, its history stays.
    /// </summary>
    public DateTimeOffset? DeletedAt { get; set; }
}

/// <summary>ERD: AssetCategory(ID, Code, CategoryName, Description) — e.g. HVAC, Electrical.</summary>
public class AssetCategory : AuditableEntity
{
    public string Code { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public string? Description { get; set; }
}

/// <summary>
/// NOT IN ERD v5 (council 21/12): how assets of a type are counted. An item has its own code and QR label and can be in
/// a maintenance plan; a lot (bulk) is many alike things under one code with a quantity (e.g. 40 ceiling lights), and a
/// case on it records how many are broken.
/// </summary>
public enum AssetTracking
{
    Item,
    Bulk,
}

/// <summary>ERD: AssetType(ID, CategoryID, Code, Name, Description) — e.g. split air conditioner.</summary>
public class AssetType : AuditableEntity
{
    public long CategoryId { get; set; }
    public AssetCategory Category { get; set; } = null!;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    /// <summary>NOT IN ERD v5 (council 21/12).</summary>
    public AssetTracking Tracking { get; set; } = AssetTracking.Item;
}

/// <summary>ERD: Manufacturers(ID, Name, PhoneNumber, Email) — the maker only (E3).</summary>
public class Manufacturer : AuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string? Email { get; set; }
}

/// <summary>ERD: Assets(ID, Name, RoomID, TypeID, ManufacturerID, HasCopyright, WarrantyEndDate).</summary>
public class Asset : AuditableEntity
{
    public string Name { get; set; } = string.Empty;

    public long RoomId { get; set; }
    public Room Room { get; set; } = null!;

    public long TypeId { get; set; }
    public AssetType Type { get; set; } = null!;

    /// <summary>Optional: the maker of an old asset may be unknown.</summary>
    public long? ManufacturerId { get; set; }
    public Manufacturer? Manufacturer { get; set; }

    /// <summary>Only the manufacturer may service it (E4).</summary>
    public bool HasCopyright { get; set; }

    public DateOnly? WarrantyEndDate { get; set; }

    // NOT IN ERD v5 (council 21/12): the asset's own details. Anything else goes in Specs as name / value rows.

    /// <summary>1 for an item; how many things a lot holds.</summary>
    public int Quantity { get; set; } = 1;

    public string? SerialNumber { get; set; }
    public string? Model { get; set; }

    /// <summary>Optional. Only the year known: it goes in <see cref="Specs"/> (team note 23/12).</summary>
    public DateOnly? ProductionDate { get; set; }
    public DateOnly? InstallDate { get; set; }

    /// <summary>Storage path of its photo ("assets/2026/12/….jpg").</summary>
    public string? PhotoPath { get; set; }

    /// <summary>Free rows such as "Capacity: 18,000 BTU" (stored as JSON).</summary>
    public List<AssetSpec> Specs { get; set; } = [];

    /// <summary>
    /// NOT IN ERD v5 (BR-10, Leader 02/11): an asset with history is never deleted, only retired. A retired asset is
    /// hidden from the report form and the QR label stops working; its history stays.
    /// </summary>
    public DateTimeOffset? RetiredAt { get; set; }

    public bool IsRetired => RetiredAt is not null;

    /// <summary>The display code printed on its QR label, like the case code (no column, Leader 09/11): AS-000012.</summary>
    public static string CodeOf(long id) => $"AS-{id:D6}";
}

/// <summary>One row of an asset's specs (council 21/12).</summary>
public class AssetSpec
{
    public string Name { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
}
