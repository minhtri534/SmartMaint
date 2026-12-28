using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartMaint.Api.Data.Migrations
{
    /// <summary>
    /// Leader 25/12: a staff member is the primary of one building at most. The primary of a deleted building is freed
    /// first. When somebody is still the primary of two buildings the index is refused: choose another primary for one of
    /// them, then run it again.
    /// </summary>
    public partial class OnePrimaryBuildingPerStaff : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE staff_building_assignments s
                SET is_primary = false
                FROM buildings b
                WHERE b.id = s.building_id AND b.deleted_at IS NOT NULL AND s.is_primary;
                """);

            migrationBuilder.CreateIndex(
                name: "ix_staff_building_assignments_primary_staff",
                table: "staff_building_assignments",
                column: "staff_id",
                unique: true,
                filter: "is_primary");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_staff_building_assignments_primary_staff",
                table: "staff_building_assignments");
        }
    }
}
