using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartMaint.Api.Data.Migrations
{
    /// <summary>
    /// Meeting note 01/12 (decision 21): a plan has its own start and end date (bounding every trigger), and each trigger
    /// its own checklist, urgency and hours (those columns were already on maintenance_work_order_details). Additive:
    /// two nullable columns, filled for the plans made before.
    /// </summary>
    public partial class PlanDatesTriggerTemplates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "end_date",
                table: "maintenance_triggers",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "start_date",
                table: "maintenance_triggers",
                type: "date",
                nullable: true);

            // Plans made before 01/12: start = the earliest first due day of their triggers; end = the latest end day, or
            // none when a trigger had no end (the plan's end is now every trigger's end).
            migrationBuilder.Sql("""
                UPDATE maintenance_triggers AS p
                SET start_date = d.first_due,
                    end_date = CASE WHEN d.open_ended THEN NULL ELSE d.last_end END
                FROM (
                    SELECT trigger_id,
                           MIN(start_date) AS first_due,
                           MAX(end_date) AS last_end,
                           BOOL_OR(end_date IS NULL) AS open_ended
                    FROM maintenance_work_order_details
                    GROUP BY trigger_id
                ) AS d
                WHERE d.trigger_id = p.id AND p.start_date IS NULL;
                """);

            migrationBuilder.AddCheckConstraint(
                name: "ck_maintenance_triggers_dates",
                table: "maintenance_triggers",
                sql: "end_date IS NULL OR start_date IS NULL OR end_date >= start_date");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_maintenance_triggers_dates",
                table: "maintenance_triggers");

            migrationBuilder.DropColumn(
                name: "end_date",
                table: "maintenance_triggers");

            migrationBuilder.DropColumn(
                name: "start_date",
                table: "maintenance_triggers");
        }
    }
}
