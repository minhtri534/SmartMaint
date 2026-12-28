using SmartMaint.Api.Entities.Accounts;

namespace SmartMaint.Api.Entities.Buildings;

/// <summary>
/// Which buildings a Staff member looks after (ERD: StaffBuildingAssignments, E7). A building has several staff;
/// IsPrimary marks the main one (E8); a staff member is the primary of one building at most. Composite key (StaffId, BuildingId).
/// </summary>
public class StaffBuildingAssignment
{
    public long StaffId { get; set; }
    public Staff Staff { get; set; } = null!;
    public long BuildingId { get; set; }
    public Building Building { get; set; } = null!;
    public bool IsPrimary { get; set; }
}

/// <summary>Which buildings a Manager looks after (ERD: ManagerBuildingAssignments, E13). Composite key.</summary>
public class ManagerBuildingAssignment
{
    public long ManagerId { get; set; }
    public Manager Manager { get; set; } = null!;
    public long BuildingId { get; set; }
    public Building Building { get; set; } = null!;
}
