using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartMaint.Api.Data.Migrations
{
    /// <summary>
    /// Database cleanup phase 3 (02/12), step 2 of 2, "contract": run it soon after the API that writes the columns of
    /// AddLinksAndTypes is live. Fills again what the API deployed before wrote in between, then makes required what the app
    /// always sets, adds the missing unique indexes and checks, and frees the names of deleted places and retired assets.
    /// Rows that break a rule are repaired first, none is deleted.
    /// </summary>
    public partial class TightenConstraints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            AddLinksAndTypes.Fill(migrationBuilder);
            migrationBuilder.Sql("ALTER TABLE maintenance_work_order_details ALTER COLUMN asset_type_id DROP DEFAULT;");
            Repair(migrationBuilder);

            migrationBuilder.DropIndex(
                name: "ix_rooms_floor_id_room_number",
                table: "rooms");

            migrationBuilder.DropCheckConstraint(
                name: "ck_maintenance_triggers_dates",
                table: "maintenance_triggers");

            migrationBuilder.DropIndex(
                name: "ix_floors_building_id_floor_number",
                table: "floors");

            migrationBuilder.DropIndex(
                name: "ix_case_tasks_repair_case_id",
                table: "case_tasks");

            migrationBuilder.DropIndex(
                name: "ix_buildings_name",
                table: "buildings");

            migrationBuilder.DropIndex(
                name: "ix_assets_room_id_name",
                table: "assets");

            migrationBuilder.AlterColumn<long>(
                name: "asset_type_id",
                table: "maintenance_work_order_details",
                type: "bigint",
                nullable: false,
                oldClrType: typeof(long),
                oldType: "bigint",
                oldNullable: true);

            migrationBuilder.AlterColumn<DateOnly>(
                name: "start_date",
                table: "maintenance_triggers",
                type: "date",
                nullable: false,
                oldClrType: typeof(DateOnly),
                oldType: "date",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "name",
                table: "maintenance_triggers",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(120)",
                oldMaxLength: 120,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "email",
                table: "accounts",
                type: "character varying(254)",
                maxLength: 254,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(254)",
                oldMaxLength: 254,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_staff_building_assignments_primary",
                table: "staff_building_assignments",
                column: "building_id",
                unique: true,
                filter: "is_primary");

            migrationBuilder.CreateIndex(
                name: "ix_rooms_floor_id_room_number",
                table: "rooms",
                columns: new[] { "floor_id", "room_number" },
                unique: true,
                filter: "deleted_at IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_maintenance_triggers_dates",
                table: "maintenance_triggers",
                sql: "end_date IS NULL OR end_date >= start_date");

            migrationBuilder.CreateIndex(
                name: "ix_floors_building_id_floor_number",
                table: "floors",
                columns: new[] { "building_id", "floor_number" },
                unique: true,
                filter: "deleted_at IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_cases_merged_into_case",
                table: "cases",
                sql: "merged_into_case_id <> id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_cases_previous_case",
                table: "cases",
                sql: "previous_case_id <> id");

            migrationBuilder.CreateIndex(
                name: "ix_case_tasks_repair_case_id",
                table: "case_tasks",
                column: "repair_case_id",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_case_tasks_done",
                table: "case_tasks",
                sql: "(done_by IS NULL) = (done_at IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_case_tasks_repair_case",
                table: "case_tasks",
                sql: "repair_case_id <> case_id");

            migrationBuilder.CreateIndex(
                name: "ix_buildings_name",
                table: "buildings",
                column: "name",
                unique: true,
                filter: "deleted_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_assets_room_id_name",
                table: "assets",
                columns: new[] { "room_id", "name" },
                unique: true,
                filter: "retired_at IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_ai_conversations_context_type",
                table: "ai_conversations",
                sql: "context_type IN ('case_request', 'chat', 'technician_suggestion')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The repaired rows stay as they are. A name used again counts twice in the old indexes: the deleted row gets its
            // id behind its name.
            migrationBuilder.Sql("""
                UPDATE buildings AS x SET name = left(x.name, 100 - length('~' || x.id)) || '~' || x.id
                WHERE x.deleted_at IS NOT NULL AND EXISTS (SELECT 1 FROM buildings o WHERE o.name = x.name AND o.id <> x.id);

                UPDATE floors AS x SET floor_number = left(x.floor_number, 10 - length('~' || x.id)) || '~' || x.id
                WHERE x.deleted_at IS NOT NULL AND EXISTS (
                    SELECT 1 FROM floors o WHERE o.building_id = x.building_id AND o.floor_number = x.floor_number AND o.id <> x.id);

                UPDATE rooms AS x SET room_number = left(x.room_number, 50 - length('~' || x.id)) || '~' || x.id
                WHERE x.deleted_at IS NOT NULL AND EXISTS (
                    SELECT 1 FROM rooms o WHERE o.floor_id = x.floor_id AND o.room_number = x.room_number AND o.id <> x.id);

                UPDATE assets AS x SET name = left(x.name, 150 - length('~' || x.id)) || '~' || x.id
                WHERE x.retired_at IS NOT NULL AND EXISTS (
                    SELECT 1 FROM assets o WHERE o.room_id = x.room_id AND o.name = x.name AND o.id <> x.id);
                """);

            migrationBuilder.DropIndex(
                name: "ix_staff_building_assignments_primary",
                table: "staff_building_assignments");

            migrationBuilder.DropIndex(
                name: "ix_rooms_floor_id_room_number",
                table: "rooms");

            migrationBuilder.DropCheckConstraint(
                name: "ck_maintenance_triggers_dates",
                table: "maintenance_triggers");

            migrationBuilder.DropIndex(
                name: "ix_floors_building_id_floor_number",
                table: "floors");

            migrationBuilder.DropCheckConstraint(
                name: "ck_cases_merged_into_case",
                table: "cases");

            migrationBuilder.DropCheckConstraint(
                name: "ck_cases_previous_case",
                table: "cases");

            migrationBuilder.DropIndex(
                name: "ix_case_tasks_repair_case_id",
                table: "case_tasks");

            migrationBuilder.DropCheckConstraint(
                name: "ck_case_tasks_done",
                table: "case_tasks");

            migrationBuilder.DropCheckConstraint(
                name: "ck_case_tasks_repair_case",
                table: "case_tasks");

            migrationBuilder.DropIndex(
                name: "ix_buildings_name",
                table: "buildings");

            migrationBuilder.DropIndex(
                name: "ix_assets_room_id_name",
                table: "assets");

            migrationBuilder.DropCheckConstraint(
                name: "ck_ai_conversations_context_type",
                table: "ai_conversations");

            migrationBuilder.AlterColumn<long>(
                name: "asset_type_id",
                table: "maintenance_work_order_details",
                type: "bigint",
                nullable: true,
                oldClrType: typeof(long),
                oldType: "bigint");

            migrationBuilder.AlterColumn<DateOnly>(
                name: "start_date",
                table: "maintenance_triggers",
                type: "date",
                nullable: true,
                oldClrType: typeof(DateOnly),
                oldType: "date");

            migrationBuilder.AlterColumn<string>(
                name: "name",
                table: "maintenance_triggers",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(120)",
                oldMaxLength: 120);

            migrationBuilder.AlterColumn<string>(
                name: "email",
                table: "accounts",
                type: "character varying(254)",
                maxLength: 254,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(254)",
                oldMaxLength: 254);

            migrationBuilder.CreateIndex(
                name: "ix_rooms_floor_id_room_number",
                table: "rooms",
                columns: new[] { "floor_id", "room_number" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_maintenance_triggers_dates",
                table: "maintenance_triggers",
                sql: "end_date IS NULL OR start_date IS NULL OR end_date >= start_date");

            migrationBuilder.CreateIndex(
                name: "ix_floors_building_id_floor_number",
                table: "floors",
                columns: new[] { "building_id", "floor_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_case_tasks_repair_case_id",
                table: "case_tasks",
                column: "repair_case_id");

            migrationBuilder.CreateIndex(
                name: "ix_buildings_name",
                table: "buildings",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_assets_room_id_name",
                table: "assets",
                columns: new[] { "room_id", "name" },
                unique: true);

            AddLinksAndTypes.SetAssetTypeDefault(migrationBuilder);
        }

        /// <summary>What the app cannot make, but a race or a hand-written row could have.</summary>
        private static void Repair(MigrationBuilder migrationBuilder) =>
            migrationBuilder.Sql("""
                -- one primary staff member per building: an active one first, then the first account
                UPDATE staff_building_assignments AS s
                SET is_primary = false
                FROM (SELECT x.staff_id, x.building_id,
                             row_number() OVER (PARTITION BY x.building_id ORDER BY (a.status = 'active') DESC, x.staff_id) AS place
                      FROM staff_building_assignments x JOIN accounts a ON a.id = x.staff_id
                      WHERE x.is_primary) AS p
                WHERE p.staff_id = s.staff_id AND p.building_id = s.building_id AND p.place > 1;

                -- no case links to itself
                UPDATE cases SET previous_case_id = NULL WHERE previous_case_id = id;
                UPDATE cases SET merged_into_case_id = NULL WHERE merged_into_case_id = id;
                UPDATE case_tasks SET repair_case_id = NULL WHERE repair_case_id = case_id;

                -- a repair case comes from one task: the first keeps the link
                UPDATE case_tasks AS t SET repair_case_id = NULL
                WHERE EXISTS (SELECT 1 FROM case_tasks x WHERE x.repair_case_id = t.repair_case_id AND x.id < t.id);

                -- who finished a task and when go together
                UPDATE case_tasks SET done_at = updated_at WHERE done_by IS NOT NULL AND done_at IS NULL;
                UPDATE case_tasks SET done_by = 'technician' WHERE done_by IS NULL AND done_at IS NOT NULL;

                -- an unknown AI feature was shown as the chat
                UPDATE ai_conversations SET context_type = 'chat'
                WHERE context_type NOT IN ('case_request', 'chat', 'technician_suggestion');
                """);
    }
}
