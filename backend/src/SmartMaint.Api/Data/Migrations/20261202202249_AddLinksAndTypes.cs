using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartMaint.Api.Data.Migrations
{
    /// <summary>
    /// Database cleanup phase 3 (02/12), step 1 of 2, "expand": safe while the API deployed before still runs. New columns
    /// (nullable, or with a default), filled from the existing rows: the asset type of a trigger, the record an audit row is
    /// about, the case of a notification, what a history row records, the kind of a cost line. Nothing gets stricter here:
    /// TightenConstraints does that, and fills again what was written in between.
    /// </summary>
    public partial class AddLinksAndTypes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_audit_logs_target_type_id",
                table: "audit_logs");

            migrationBuilder.AddColumn<long>(
                name: "case_id",
                table: "notifications",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "asset_type_id",
                table: "maintenance_work_order_details",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "kind",
                table: "costs",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "other");

            migrationBuilder.AddColumn<string>(
                name: "event_type",
                table: "case_status_history",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "status_change");

            migrationBuilder.AddColumn<long>(
                name: "target_id",
                table: "audit_logs",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_notifications_case_id",
                table: "notifications",
                column: "case_id");

            migrationBuilder.CreateIndex(
                name: "ix_maintenance_work_order_details_asset_type_id",
                table: "maintenance_work_order_details",
                column: "asset_type_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_costs_kind",
                table: "costs",
                sql: "kind IN ('other', 'labour')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_case_status_history_event_type",
                table: "case_status_history",
                sql: "event_type IN ('status_change', 'deadline_moved', 'not_an_emergency', 'outside_requested', 'handed_over', 'log_third_party', 'log_workaround', 'log_customer_update', 'log_other')");

            migrationBuilder.CreateIndex(
                name: "ix_audit_logs_target_type_id_target_id",
                table: "audit_logs",
                columns: new[] { "target_type_id", "target_id" });

            migrationBuilder.AddForeignKey(
                name: "fk_maintenance_work_order_details_asset_types_asset_type_id",
                table: "maintenance_work_order_details",
                column: "asset_type_id",
                principalTable: "asset_types",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_notifications_cases_case_id",
                table: "notifications",
                column: "case_id",
                principalTable: "cases",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            Fill(migrationBuilder);
            SetAssetTypeDefault(migrationBuilder);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The filled e-mails, plan names and start dates are right either way, they stay.
            migrationBuilder.DropForeignKey(
                name: "fk_maintenance_work_order_details_asset_types_asset_type_id",
                table: "maintenance_work_order_details");

            migrationBuilder.DropForeignKey(
                name: "fk_notifications_cases_case_id",
                table: "notifications");

            migrationBuilder.DropIndex(
                name: "ix_notifications_case_id",
                table: "notifications");

            migrationBuilder.DropIndex(
                name: "ix_maintenance_work_order_details_asset_type_id",
                table: "maintenance_work_order_details");

            migrationBuilder.DropCheckConstraint(
                name: "ck_costs_kind",
                table: "costs");

            migrationBuilder.DropCheckConstraint(
                name: "ck_case_status_history_event_type",
                table: "case_status_history");

            migrationBuilder.DropIndex(
                name: "ix_audit_logs_target_type_id_target_id",
                table: "audit_logs");

            migrationBuilder.DropColumn(
                name: "case_id",
                table: "notifications");

            migrationBuilder.DropColumn(
                name: "asset_type_id",
                table: "maintenance_work_order_details");

            migrationBuilder.DropColumn(
                name: "kind",
                table: "costs");

            migrationBuilder.DropColumn(
                name: "event_type",
                table: "case_status_history");

            migrationBuilder.DropColumn(
                name: "target_id",
                table: "audit_logs");

            migrationBuilder.CreateIndex(
                name: "ix_audit_logs_target_type_id",
                table: "audit_logs",
                column: "target_type_id");
        }

        /// <summary>
        /// Also run by TightenConstraints: the API deployed before may have written rows in between. Only touches rows that
        /// are still empty or on the column's default.
        /// </summary>
        internal static void Fill(MigrationBuilder migrationBuilder)
        {
            // The kind of asset of a trigger: the one most of its assets have (the app never mixed them). A trigger without
            // any asset gets the first type.
            migrationBuilder.Sql("""
                UPDATE maintenance_work_order_details AS d
                SET asset_type_id = (SELECT a.type_id
                                     FROM maintenance_work_order_assets x JOIN assets a ON a.id = x.asset_id
                                     WHERE x.work_order_detail_id = d.id
                                     GROUP BY a.type_id
                                     ORDER BY count(*) DESC, a.type_id
                                     LIMIT 1)
                WHERE NOT EXISTS (SELECT 1
                                  FROM maintenance_work_order_assets x JOIN assets a ON a.id = x.asset_id
                                  WHERE x.work_order_detail_id = d.id AND a.type_id = d.asset_type_id)
                  AND EXISTS (SELECT 1 FROM maintenance_work_order_assets x WHERE x.work_order_detail_id = d.id);

                UPDATE maintenance_work_order_details
                SET asset_type_id = (SELECT min(id) FROM asset_types)
                WHERE asset_type_id IS NULL;
                """);

            // What an audit row is about: the JSON starts with the record's id, or with its code (cases, change lists).
            migrationBuilder.Sql("""
                UPDATE audit_logs
                SET target_id = COALESCE(
                    substring(COALESCE(new_value, old_value) from '^\{"id":(\d{1,18})[,}]'),
                    substring(COALESCE(new_value, old_value) from '^\{"code":"C[SL]-(\d{1,18})"'))::bigint
                WHERE target_id IS NULL;
                """);

            // The case of a notification: the first case code of its text, as the web read it.
            migrationBuilder.Sql("""
                UPDATE notifications AS n
                SET case_id = c.id
                FROM cases AS c
                WHERE n.case_id IS NULL AND c.id = substring(n.details from '\mCS-(\d{6,18})\M')::bigint;
                """);

            // What a history row records, from how its reason starts. A deadline move and a log line keep the status, so a
            // free text that happens to start the same is not taken for one.
            migrationBuilder.Sql("""
                UPDATE case_status_history AS h
                SET event_type = x.event_type
                FROM (SELECT id,
                             CASE
                                 WHEN reason LIKE 'Not an emergency%' THEN 'not_an_emergency'
                                 WHEN on_hold AND reason LIKE 'Needs the staff''s decision%' THEN 'outside_requested'
                                 WHEN on_hold AND reason LIKE 'Handed to an outside party%' THEN 'handed_over'
                                 WHEN kept AND reason LIKE 'Deadline moved%' THEN 'deadline_moved'
                                 WHEN kept AND reason LIKE 'Third party called: %' THEN 'log_third_party'
                                 WHEN kept AND reason LIKE 'Temporary measure: %' THEN 'log_workaround'
                                 WHEN kept AND reason LIKE 'Update for the customer: %' THEN 'log_customer_update'
                                 WHEN kept AND reason LIKE 'Note: %' THEN 'log_other'
                             END AS event_type
                      FROM (SELECT r.id, r.reason,
                                   s.name = 'on_hold' AS on_hold,
                                   r.new_status_id = LAG(r.new_status_id) OVER (PARTITION BY r.case_id ORDER BY r.changed_at, r.id) AS kept
                            FROM case_status_history r JOIN case_statuses s ON s.id = r.new_status_id) AS rows) AS x
                WHERE h.id = x.id AND x.event_type IS NOT NULL AND h.event_type = 'status_change';
                """);

            // The labour line the system wrote: no receipt, entered by nobody.
            migrationBuilder.Sql("""
                UPDATE costs SET kind = 'labour'
                WHERE kind = 'other' AND name = 'Labour' AND receipt_code IS NULL AND receipt_image IS NULL AND added_by_id IS NULL;
                """);

            // What TightenConstraints makes required: an account without e-mail gets an address nobody owns (it cannot sign
            // in anyway), a plan without name shows what the app showed for it, its start is that of its first asset.
            migrationBuilder.Sql("""
                UPDATE accounts SET email = username || '@no-email.invalid' WHERE email IS NULL OR btrim(email) = '';

                UPDATE maintenance_triggers AS p
                SET name = left(COALESCE(
                    (SELECT concat_ws(' · ', c.name, b.name)
                     FROM maintenance_work_order_details d
                     JOIN case_checklists c ON c.id = d.checklist_id
                     LEFT JOIN maintenance_work_order_assets x ON x.work_order_detail_id = d.id
                     LEFT JOIN assets a ON a.id = x.asset_id
                     LEFT JOIN rooms r ON r.id = a.room_id
                     LEFT JOIN floors f ON f.id = r.floor_id
                     LEFT JOIN buildings b ON b.id = f.building_id
                     WHERE d.trigger_id = p.id
                     ORDER BY d.id, b.name
                     LIMIT 1), 'Maintenance plan'), 120)
                WHERE p.name IS NULL OR btrim(p.name) = '';

                UPDATE maintenance_triggers AS p
                SET start_date = LEAST(
                    COALESCE((SELECT min(x.start_time)
                              FROM maintenance_work_order_details d
                              JOIN maintenance_work_order_assets x ON x.work_order_detail_id = d.id
                              WHERE d.trigger_id = p.id), p.created_at::date),
                    p.end_date)
                WHERE p.start_date IS NULL;
                """);
        }

        /// <summary>
        /// Until TightenConstraints: a trigger added by the API deployed before, which does not know the column, gets the
        /// first type (Fill corrects it), so the new API can always read it.
        /// </summary>
        internal static void SetAssetTypeDefault(MigrationBuilder migrationBuilder) =>
            migrationBuilder.Sql("""
                DO $default$
                DECLARE
                    first_type bigint := (SELECT min(id) FROM asset_types);
                BEGIN
                    IF first_type IS NOT NULL THEN
                        EXECUTE format('ALTER TABLE maintenance_work_order_details ALTER COLUMN asset_type_id SET DEFAULT %s', first_type);
                    END IF;
                END
                $default$;
                """);
    }
}
