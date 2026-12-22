using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SmartMaint.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddVersionsAndPlanDueDates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "version",
                table: "maintenance_plans",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "missed_deadline_before",
                table: "cases",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateOnly>(
                name: "plan_due_date",
                table: "cases",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "version",
                table: "cases",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "version",
                table: "asset_change_lists",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "target_updated_at",
                table: "asset_change_items",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.InsertData(
                table: "audit_log_target_operations",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { 13L, "sign_in_failed" },
                    { 14L, "account_locked" },
                    { 15L, "change_password" }
                });

            // Work orders made before this migration: their due day is in the description the job wrote. Of two for the same
            // asset and day only the first gets it, so the unique index can be made.
            migrationBuilder.Sql("""
                UPDATE cases c SET plan_due_date = x.due
                FROM (SELECT id, due, row_number() OVER (PARTITION BY trigger_work_order_id, asset_id, due ORDER BY id) AS n
                      FROM (SELECT id, trigger_work_order_id, asset_id,
                                   substring(description from 'due ([0-9]{4}-[0-9]{2}-[0-9]{2}) \(plan #')::date AS due
                            FROM cases WHERE trigger_work_order_id IS NOT NULL AND previous_case_id IS NULL) d
                      WHERE due IS NOT NULL) x
                WHERE x.id = c.id AND x.n = 1;
                """);

            migrationBuilder.CreateIndex(
                name: "ux_cases_trigger_asset_plan_due_date",
                table: "cases",
                columns: new[] { "trigger_work_order_id", "asset_id", "plan_due_date" },
                unique: true,
                filter: "plan_due_date IS NOT NULL AND previous_case_id IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_cases_trigger_asset_plan_due_date",
                table: "cases");

            migrationBuilder.DeleteData(
                table: "audit_log_target_operations",
                keyColumn: "id",
                keyValue: 13L);

            migrationBuilder.DeleteData(
                table: "audit_log_target_operations",
                keyColumn: "id",
                keyValue: 14L);

            migrationBuilder.DeleteData(
                table: "audit_log_target_operations",
                keyColumn: "id",
                keyValue: 15L);

            migrationBuilder.DropColumn(
                name: "version",
                table: "maintenance_plans");

            migrationBuilder.DropColumn(
                name: "missed_deadline_before",
                table: "cases");

            migrationBuilder.DropColumn(
                name: "plan_due_date",
                table: "cases");

            migrationBuilder.DropColumn(
                name: "version",
                table: "cases");

            migrationBuilder.DropColumn(
                name: "version",
                table: "asset_change_lists");

            migrationBuilder.DropColumn(
                name: "target_updated_at",
                table: "asset_change_items");
        }
    }
}
