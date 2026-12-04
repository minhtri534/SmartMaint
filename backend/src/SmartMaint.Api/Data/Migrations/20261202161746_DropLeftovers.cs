using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SmartMaint.Api.Data.Migrations
{
    /// <summary>
    /// Database cleanup phase 1 (02/12), step 2 of 2, "contract": drops the two tables and the columns nothing uses any
    /// more. Run it only once the API that no longer reads them is live (after RelaxLeftoverColumns): the API deployed
    /// before fails on the missing columns. Down brings the structure back, with the values that can be worked out again;
    /// the dropped texts, the outside parties and the replacement requests are gone.
    /// </summary>
    public partial class DropLeftovers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Once more: the API deployed before may have written rows after RelaxLeftoverColumns.
            RelaxLeftoverColumns.CopyWhatStays(migrationBuilder);

            migrationBuilder.DropForeignKey(
                name: "fk_asset_change_lists_buildings_building_id",
                table: "asset_change_lists");

            migrationBuilder.DropForeignKey(
                name: "fk_assets_assets_replaces_asset_id",
                table: "assets");

            migrationBuilder.DropForeignKey(
                name: "fk_audit_logs_admins_admin_id",
                table: "audit_logs");

            migrationBuilder.DropForeignKey(
                name: "fk_case_categories_priority_levels_default_priority_id",
                table: "case_categories");

            migrationBuilder.DropForeignKey(
                name: "fk_case_checklists_case_categories_category_id",
                table: "case_checklists");

            migrationBuilder.DropForeignKey(
                name: "fk_customers_rooms_room_id",
                table: "customers");

            migrationBuilder.DropForeignKey(
                name: "fk_maintenance_triggers_frequency_types_frequency_type_id",
                table: "maintenance_triggers");

            migrationBuilder.DropTable(
                name: "asset_replacement_requests");

            migrationBuilder.DropTable(
                name: "case_third_parties");

            migrationBuilder.DropCheckConstraint(
                name: "ck_maintenance_work_order_details_end_date",
                table: "maintenance_work_order_details");

            migrationBuilder.DropIndex(
                name: "ix_maintenance_triggers_frequency_type_id",
                table: "maintenance_triggers");

            migrationBuilder.DropCheckConstraint(
                name: "ck_maintenance_triggers_frequency",
                table: "maintenance_triggers");

            migrationBuilder.DropCheckConstraint(
                name: "ck_maintenance_triggers_lead_days",
                table: "maintenance_triggers");

            migrationBuilder.DropIndex(
                name: "ix_customers_room_id",
                table: "customers");

            migrationBuilder.DropIndex(
                name: "ix_cases_previous_case_id",
                table: "cases");

            migrationBuilder.DropCheckConstraint(
                name: "ck_cases_assessment_recommendation",
                table: "cases");

            migrationBuilder.DropCheckConstraint(
                name: "ck_cases_estimated_completion_hours",
                table: "cases");

            migrationBuilder.DropCheckConstraint(
                name: "ck_cases_hold_reason",
                table: "cases");

            migrationBuilder.DropCheckConstraint(
                name: "ck_case_images_kind",
                table: "case_images");

            migrationBuilder.DropIndex(
                name: "ix_case_checklists_category_id",
                table: "case_checklists");

            migrationBuilder.DropIndex(
                name: "ix_case_categories_default_priority_id",
                table: "case_categories");

            migrationBuilder.DropIndex(
                name: "ix_audit_logs_admin_id",
                table: "audit_logs");

            migrationBuilder.DropIndex(
                name: "ix_assets_replaces_asset_id",
                table: "assets");

            migrationBuilder.DropCheckConstraint(
                name: "ck_asset_types_expected_life_years",
                table: "asset_types");

            migrationBuilder.DropIndex(
                name: "ix_asset_change_lists_building_id_status",
                table: "asset_change_lists");

            // change_role and import: nothing has written them since 18/11. A row an old audit entry points at stays.
            migrationBuilder.Sql("""
                DELETE FROM audit_log_target_operations AS o
                WHERE o.id IN (4, 11) AND NOT EXISTS (SELECT 1 FROM audit_logs a WHERE a.operation_id = o.id);
                """);

            migrationBuilder.DropColumn(
                name: "is_common_area",
                table: "rooms");

            migrationBuilder.DropColumn(
                name: "end_date",
                table: "maintenance_work_order_details");

            migrationBuilder.DropColumn(
                name: "start_date",
                table: "maintenance_work_order_details");

            migrationBuilder.DropColumn(
                name: "frequency",
                table: "maintenance_triggers");

            migrationBuilder.DropColumn(
                name: "frequency_type_id",
                table: "maintenance_triggers");

            migrationBuilder.DropColumn(
                name: "lead_days",
                table: "maintenance_triggers");

            migrationBuilder.DropColumn(
                name: "room_id",
                table: "customers");

            migrationBuilder.DropColumn(
                name: "description",
                table: "checklist_tasks");

            migrationBuilder.DropColumn(
                name: "assessment_recommendation",
                table: "cases");

            migrationBuilder.DropColumn(
                name: "estimated_completion_hours",
                table: "cases");

            migrationBuilder.DropColumn(
                name: "hold_until",
                table: "cases");

            migrationBuilder.DropColumn(
                name: "is_survey",
                table: "cases");

            migrationBuilder.DropColumn(
                name: "made_safe_at",
                table: "cases");

            migrationBuilder.DropColumn(
                name: "parts_used",
                table: "cases");

            migrationBuilder.DropColumn(
                name: "reassigned_at",
                table: "cases");

            migrationBuilder.DropColumn(
                name: "replacement_model",
                table: "cases");

            migrationBuilder.DropColumn(
                name: "replacement_serial",
                table: "cases");

            migrationBuilder.DropColumn(
                name: "root_cause",
                table: "cases");

            migrationBuilder.DropColumn(
                name: "notes",
                table: "case_images");

            migrationBuilder.DropColumn(
                name: "category_id",
                table: "case_checklists");

            migrationBuilder.DropColumn(
                name: "default_priority_id",
                table: "case_categories");

            migrationBuilder.DropColumn(
                name: "is_emergency",
                table: "case_categories");

            migrationBuilder.DropColumn(
                name: "photo_required",
                table: "case_categories");

            migrationBuilder.DropColumn(
                name: "admin_id",
                table: "audit_logs");

            migrationBuilder.DropColumn(
                name: "replaces_asset_id",
                table: "assets");

            migrationBuilder.DropColumn(
                name: "expected_life_years",
                table: "asset_types");

            migrationBuilder.DropColumn(
                name: "building_id",
                table: "asset_change_lists");

            migrationBuilder.DropColumn(
                name: "context_id",
                table: "ai_conversations");

            migrationBuilder.AlterColumn<long>(
                name: "account_id",
                table: "audit_logs",
                type: "bigint",
                nullable: false,
                oldClrType: typeof(long),
                oldType: "bigint",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_cases_previous_case_id",
                table: "cases",
                column: "previous_case_id",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_cases_hold_reason",
                table: "cases",
                sql: "hold_reason IN ('waiting_staff_decision', 'waiting_third_party')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_case_images_kind",
                table: "case_images",
                sql: "kind IN ('report', 'assessment')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_cases_previous_case_id",
                table: "cases");

            migrationBuilder.DropCheckConstraint(
                name: "ck_cases_hold_reason",
                table: "cases");

            migrationBuilder.DropCheckConstraint(
                name: "ck_case_images_kind",
                table: "case_images");

            migrationBuilder.AddColumn<bool>(
                name: "is_common_area",
                table: "rooms",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateOnly>(
                name: "end_date",
                table: "maintenance_work_order_details",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "start_date",
                table: "maintenance_work_order_details",
                type: "date",
                nullable: false,
                defaultValueSql: "CURRENT_DATE");

            migrationBuilder.AddColumn<int>(
                name: "frequency",
                table: "maintenance_triggers",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<long>(
                name: "frequency_type_id",
                table: "maintenance_triggers",
                type: "bigint",
                nullable: false,
                defaultValue: 3L);

            migrationBuilder.AddColumn<int>(
                name: "lead_days",
                table: "maintenance_triggers",
                type: "integer",
                nullable: false,
                defaultValue: 3);

            migrationBuilder.AddColumn<long>(
                name: "room_id",
                table: "customers",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "description",
                table: "checklist_tasks",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "assessment_recommendation",
                table: "cases",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "estimated_completion_hours",
                table: "cases",
                type: "numeric(6,2)",
                precision: 6,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "hold_until",
                table: "cases",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_survey",
                table: "cases",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "made_safe_at",
                table: "cases",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "parts_used",
                table: "cases",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "reassigned_at",
                table: "cases",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "replacement_model",
                table: "cases",
                type: "character varying(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "replacement_serial",
                table: "cases",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "root_cause",
                table: "cases",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "notes",
                table: "case_images",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "category_id",
                table: "case_checklists",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "default_priority_id",
                table: "case_categories",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_emergency",
                table: "case_categories",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "photo_required",
                table: "case_categories",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AlterColumn<long>(
                name: "account_id",
                table: "audit_logs",
                type: "bigint",
                nullable: true,
                oldClrType: typeof(long),
                oldType: "bigint");

            migrationBuilder.AddColumn<long>(
                name: "admin_id",
                table: "audit_logs",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "replaces_asset_id",
                table: "assets",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "expected_life_years",
                table: "asset_types",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "building_id",
                table: "asset_change_lists",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "context_id",
                table: "ai_conversations",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "asset_replacement_requests",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    case_id = table.Column<long>(type: "bigint", nullable: false),
                    new_asset_id = table.Column<long>(type: "bigint", nullable: true),
                    old_asset_id = table.Column<long>(type: "bigint", nullable: false),
                    requested_by_id = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    dismiss_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    finished_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    new_model = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    new_serial = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_asset_replacement_requests", x => x.id);
                    table.CheckConstraint("ck_asset_replacement_requests_status", "status IN ('open', 'done', 'dismissed')");
                    table.ForeignKey(
                        name: "fk_asset_replacement_requests_assets_new_asset_id",
                        column: x => x.new_asset_id,
                        principalTable: "assets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_asset_replacement_requests_assets_old_asset_id",
                        column: x => x.old_asset_id,
                        principalTable: "assets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_asset_replacement_requests_cases_case_id",
                        column: x => x.case_id,
                        principalTable: "cases",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_asset_replacement_requests_staff_requested_by_id",
                        column: x => x.requested_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "case_third_parties",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    case_id = table.Column<long>(type: "bigint", nullable: false),
                    appointment_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    company_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    contact = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    decided_by = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    decision_go = table.Column<bool>(type: "boolean", nullable: true),
                    evidence_image = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    finished_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    job = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    quote_bearer = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    quote_reminded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    quote_sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    quote_sent_to = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    redo_count = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_case_third_parties", x => x.id);
                    table.CheckConstraint("ck_case_third_parties_job", "job IN ('repair', 'replace')");
                    table.CheckConstraint("ck_case_third_parties_kind", "kind IN ('warranty', 'contract', 'quote')");
                    table.CheckConstraint("ck_case_third_parties_quote_bearer", "quote_bearer IN ('building', 'customer')");
                    table.CheckConstraint("ck_case_third_parties_redo_count", "redo_count >= 0");
                    table.CheckConstraint("ck_case_third_parties_status", "status IN ('quoting', 'awaiting_decision', 'working', 'failed_check', 'declined', 'done', 'cancelled')");
                    table.ForeignKey(
                        name: "fk_case_third_parties_cases_case_id",
                        column: x => x.case_id,
                        principalTable: "cases",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            // Like every table (CONVENTIONS 4): no policy, so only the API's own connection reads them.
            migrationBuilder.Sql("""
                ALTER TABLE asset_replacement_requests ENABLE ROW LEVEL SECURITY;
                ALTER TABLE case_third_parties ENABLE ROW LEVEL SECURITY;
                """);

            migrationBuilder.Sql("""
                INSERT INTO audit_log_target_operations (id, name) VALUES (4, 'change_role'), (11, 'import')
                ON CONFLICT (id) DO NOTHING;
                """);

            // The values that can be worked out again.
            RelaxLeftoverColumns.SetDefaults(migrationBuilder);
            migrationBuilder.Sql("""
                UPDATE case_categories SET default_priority_id = DEFAULT;
                UPDATE case_checklists SET category_id = DEFAULT;
                ALTER TABLE case_categories ALTER COLUMN default_priority_id SET NOT NULL;
                ALTER TABLE case_checklists ALTER COLUMN category_id SET NOT NULL;

                UPDATE audit_logs SET admin_id = account_id WHERE account_id IN (SELECT id FROM admins);

                UPDATE cases AS c SET reassigned_at = c.closed_at
                WHERE EXISTS (SELECT 1 FROM cases n WHERE n.previous_case_id = c.id);

                UPDATE maintenance_work_order_details AS d
                SET start_date = a.first_due,
                    end_date = (SELECT p.end_date FROM maintenance_triggers p WHERE p.id = d.trigger_id)
                FROM (SELECT work_order_detail_id, MIN(start_time) AS first_due
                      FROM maintenance_work_order_assets GROUP BY work_order_detail_id) AS a
                WHERE a.work_order_detail_id = d.id;

                UPDATE maintenance_triggers AS p
                SET frequency = d.frequency, frequency_type_id = d.frequency_type_id, lead_days = d.lead_days
                FROM (SELECT DISTINCT ON (trigger_id) trigger_id, frequency, frequency_type_id, lead_days
                      FROM maintenance_work_order_details ORDER BY trigger_id, id) AS d
                WHERE d.trigger_id = p.id;
                """);

            migrationBuilder.AddCheckConstraint(
                name: "ck_maintenance_work_order_details_end_date",
                table: "maintenance_work_order_details",
                sql: "end_date IS NULL OR end_date >= start_date");

            migrationBuilder.CreateIndex(
                name: "ix_maintenance_triggers_frequency_type_id",
                table: "maintenance_triggers",
                column: "frequency_type_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_maintenance_triggers_frequency",
                table: "maintenance_triggers",
                sql: "frequency > 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_maintenance_triggers_lead_days",
                table: "maintenance_triggers",
                sql: "lead_days >= 0");

            migrationBuilder.CreateIndex(
                name: "ix_customers_room_id",
                table: "customers",
                column: "room_id");

            migrationBuilder.CreateIndex(
                name: "ix_cases_previous_case_id",
                table: "cases",
                column: "previous_case_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_cases_assessment_recommendation",
                table: "cases",
                sql: "assessment_recommendation IN ('repairable', 'replace', 'specialist')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_cases_estimated_completion_hours",
                table: "cases",
                sql: "estimated_completion_hours IS NULL OR estimated_completion_hours > 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_cases_hold_reason",
                table: "cases",
                sql: "hold_reason IN ('waiting_parts', 'waiting_customer', 'waiting_staff_decision', 'waiting_third_party')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_case_images_kind",
                table: "case_images",
                sql: "kind IN ('report', 'before', 'after', 'assessment')");

            migrationBuilder.CreateIndex(
                name: "ix_case_checklists_category_id",
                table: "case_checklists",
                column: "category_id");

            migrationBuilder.CreateIndex(
                name: "ix_case_categories_default_priority_id",
                table: "case_categories",
                column: "default_priority_id");

            migrationBuilder.CreateIndex(
                name: "ix_audit_logs_admin_id",
                table: "audit_logs",
                column: "admin_id");

            migrationBuilder.CreateIndex(
                name: "ix_assets_replaces_asset_id",
                table: "assets",
                column: "replaces_asset_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_asset_types_expected_life_years",
                table: "asset_types",
                sql: "expected_life_years IS NULL OR expected_life_years BETWEEN 1 AND 100");

            migrationBuilder.CreateIndex(
                name: "ix_asset_change_lists_building_id_status",
                table: "asset_change_lists",
                columns: new[] { "building_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_asset_replacement_requests_case_id",
                table: "asset_replacement_requests",
                column: "case_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_asset_replacement_requests_new_asset_id",
                table: "asset_replacement_requests",
                column: "new_asset_id");

            migrationBuilder.CreateIndex(
                name: "ix_asset_replacement_requests_old_asset_id",
                table: "asset_replacement_requests",
                column: "old_asset_id");

            migrationBuilder.CreateIndex(
                name: "ix_asset_replacement_requests_requested_by_id",
                table: "asset_replacement_requests",
                column: "requested_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_case_third_parties_case_id",
                table: "case_third_parties",
                column: "case_id");

            migrationBuilder.AddForeignKey(
                name: "fk_asset_change_lists_buildings_building_id",
                table: "asset_change_lists",
                column: "building_id",
                principalTable: "buildings",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_assets_assets_replaces_asset_id",
                table: "assets",
                column: "replaces_asset_id",
                principalTable: "assets",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_audit_logs_admins_admin_id",
                table: "audit_logs",
                column: "admin_id",
                principalTable: "admins",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_case_categories_priority_levels_default_priority_id",
                table: "case_categories",
                column: "default_priority_id",
                principalTable: "priority_levels",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_case_checklists_case_categories_category_id",
                table: "case_checklists",
                column: "category_id",
                principalTable: "case_categories",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_customers_rooms_room_id",
                table: "customers",
                column: "room_id",
                principalTable: "rooms",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_maintenance_triggers_frequency_types_frequency_type_id",
                table: "maintenance_triggers",
                column: "frequency_type_id",
                principalTable: "frequency_types",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
