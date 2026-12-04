using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartMaint.Api.Data.Migrations
{
    /// <summary>
    /// Database cleanup phase 2 (02/12), step 2 of 2, "contract": drops the 18 columns of cases that moved to the tables of
    /// AddCaseSheets (46 to 28 columns). Run it only once the API that no longer reads them is live: the API deployed before
    /// fails on the missing columns. Down brings the columns back with their values.
    /// </summary>
    public partial class DropCaseSheetColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Once more: the API deployed before may have written rows after AddCaseSheets.
            AddCaseSheets.CopyToSheets(migrationBuilder);
            migrationBuilder.Sql("DROP TABLE case_sheets_copied;");

            migrationBuilder.DropCheckConstraint(
                name: "ck_cases_incident_follow_up",
                table: "cases");

            migrationBuilder.DropCheckConstraint(
                name: "ck_cases_rating_stars",
                table: "cases");

            migrationBuilder.DropColumn(
                name: "accept_reminded_at",
                table: "cases");

            migrationBuilder.DropColumn(
                name: "assessed_at",
                table: "cases");

            migrationBuilder.DropColumn(
                name: "assessment_cause",
                table: "cases");

            migrationBuilder.DropColumn(
                name: "assessment_condition",
                table: "cases");

            migrationBuilder.DropColumn(
                name: "backup_alerted_at",
                table: "cases");

            migrationBuilder.DropColumn(
                name: "incident_damage",
                table: "cases");

            migrationBuilder.DropColumn(
                name: "incident_follow_up",
                table: "cases");

            migrationBuilder.DropColumn(
                name: "incident_lessons",
                table: "cases");

            migrationBuilder.DropColumn(
                name: "incident_reported_at",
                table: "cases");

            migrationBuilder.DropColumn(
                name: "manager_alerted_at",
                table: "cases");

            migrationBuilder.DropColumn(
                name: "not_fixed_at",
                table: "cases");

            migrationBuilder.DropColumn(
                name: "not_fixed_reason",
                table: "cases");

            migrationBuilder.DropColumn(
                name: "outsourced_at",
                table: "cases");

            migrationBuilder.DropColumn(
                name: "rated_at",
                table: "cases");

            migrationBuilder.DropColumn(
                name: "rating_comment",
                table: "cases");

            migrationBuilder.DropColumn(
                name: "rating_stars",
                table: "cases");

            migrationBuilder.DropColumn(
                name: "sla_overdue_notified_at",
                table: "cases");

            migrationBuilder.DropColumn(
                name: "sla_warned_at",
                table: "cases");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "accept_reminded_at",
                table: "cases",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "assessed_at",
                table: "cases",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "assessment_cause",
                table: "cases",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "assessment_condition",
                table: "cases",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "backup_alerted_at",
                table: "cases",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "incident_damage",
                table: "cases",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "incident_follow_up",
                table: "cases",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "incident_lessons",
                table: "cases",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "incident_reported_at",
                table: "cases",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "manager_alerted_at",
                table: "cases",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "not_fixed_at",
                table: "cases",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "not_fixed_reason",
                table: "cases",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "outsourced_at",
                table: "cases",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "rated_at",
                table: "cases",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "rating_comment",
                table: "cases",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "rating_stars",
                table: "cases",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "sla_overdue_notified_at",
                table: "cases",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "sla_warned_at",
                table: "cases",
                type: "timestamp with time zone",
                nullable: true);

            AddCaseSheets.CopyToCases(migrationBuilder);
            AddCaseSheets.CreateCopiedTable(migrationBuilder);
            AddCaseSheets.RememberCopied(migrationBuilder);

            migrationBuilder.AddCheckConstraint(
                name: "ck_cases_incident_follow_up",
                table: "cases",
                sql: "incident_follow_up IN ('none', 'preventive_plan', 'replacement_review')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_cases_rating_stars",
                table: "cases",
                sql: "rating_stars IS NULL OR rating_stars BETWEEN 1 AND 5");
        }
    }
}
