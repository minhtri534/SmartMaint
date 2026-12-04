using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartMaint.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPendingEmergencyAlerts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_case_alerts_kind",
                table: "case_alerts");

            migrationBuilder.AddCheckConstraint(
                name: "ck_case_alerts_kind",
                table: "case_alerts",
                sql: "kind IN ('sla_warning', 'sla_overdue', 'accept_reminder', 'backup_alert', 'manager_alert', 'pending_staff_alert', 'pending_manager_alert')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_case_alerts_kind",
                table: "case_alerts");

            migrationBuilder.AddCheckConstraint(
                name: "ck_case_alerts_kind",
                table: "case_alerts",
                sql: "kind IN ('sla_warning', 'sla_overdue', 'accept_reminder', 'backup_alert', 'manager_alert')");
        }
    }
}
