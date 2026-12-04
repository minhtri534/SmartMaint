using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartMaint.Api.Data.Migrations
{
    /// <summary>
    /// Database cleanup phase 1 (02/12), step 1 of 2, "expand": safe while the API deployed before still runs. The columns
    /// DropLeftovers removes get a default, so code that no longer writes them can insert, and the values that stay useful
    /// are copied to the columns that remain. Nothing is dropped here.
    /// </summary>
    public partial class RelaxLeftoverColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            SetDefaults(migrationBuilder);
            CopyWhatStays(migrationBuilder);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The copied values are right either way, they stay.
            migrationBuilder.Sql("""
                ALTER TABLE rooms ALTER COLUMN is_common_area DROP DEFAULT;
                ALTER TABLE case_categories
                    ALTER COLUMN is_emergency DROP DEFAULT,
                    ALTER COLUMN photo_required DROP DEFAULT,
                    ALTER COLUMN default_priority_id DROP DEFAULT;
                ALTER TABLE maintenance_triggers
                    ALTER COLUMN frequency DROP DEFAULT,
                    ALTER COLUMN frequency_type_id DROP DEFAULT,
                    ALTER COLUMN lead_days DROP DEFAULT;
                ALTER TABLE case_checklists ALTER COLUMN category_id DROP DEFAULT;
                """);
        }

        /// <summary>Also run by the Down of DropLeftovers.</summary>
        internal static void SetDefaults(MigrationBuilder migrationBuilder)
        {
            // NOT NULL columns the new code stops writing (cases.is_survey and the trigger's start_date have a default).
            migrationBuilder.Sql("""
                ALTER TABLE rooms ALTER COLUMN is_common_area SET DEFAULT false;
                ALTER TABLE case_categories
                    ALTER COLUMN is_emergency SET DEFAULT false,
                    ALTER COLUMN photo_required SET DEFAULT false;
                ALTER TABLE maintenance_triggers
                    ALTER COLUMN frequency SET DEFAULT 1,
                    ALTER COLUMN frequency_type_id SET DEFAULT 3,
                    ALTER COLUMN lead_days SET DEFAULT 3;
                """);

            // The two required foreign keys: their default is an existing row (nothing to do on an empty database, where
            // DropLeftovers follows before the first insert). Work orders share the archived category
            // "General · Preventive maintenance", so it is made here when no checklist has made it yet.
            migrationBuilder.Sql("""
                DO $relax$
                DECLARE
                    normal_id   bigint := (SELECT id FROM priority_levels WHERE code = 'normal');
                    category_id bigint;
                BEGIN
                    IF normal_id IS NULL THEN
                        RETURN;
                    END IF;

                    EXECUTE format('ALTER TABLE case_categories ALTER COLUMN default_priority_id SET DEFAULT %s', normal_id);

                    INSERT INTO case_categories (group_name, name, default_priority_id, archived_at)
                    VALUES ('General', 'Preventive maintenance', normal_id, now())
                    ON CONFLICT (group_name, name) DO NOTHING;
                    SELECT c.id INTO category_id FROM case_categories c
                    WHERE c.group_name = 'General' AND c.name = 'Preventive maintenance';
                    EXECUTE format('ALTER TABLE case_checklists ALTER COLUMN category_id SET DEFAULT %s', category_id);
                END
                $relax$;
                """);
        }

        /// <summary>Also run by DropLeftovers: the API deployed before may have written rows in between.</summary>
        internal static void CopyWhatStays(MigrationBuilder migrationBuilder) =>
            migrationBuilder.Sql("""
                -- the actor of an audit row
                UPDATE audit_logs SET account_id = admin_id WHERE account_id IS NULL AND admin_id IS NOT NULL;

                -- an asset row without its own last day followed its trigger's
                UPDATE maintenance_work_order_assets AS a
                SET end_time = d.end_date
                FROM maintenance_work_order_details AS d
                WHERE d.id = a.work_order_detail_id AND a.end_time IS NULL AND d.end_date IS NOT NULL;

                -- photo kinds and hold reasons nothing writes any more
                UPDATE case_images SET kind = 'report' WHERE kind IN ('before', 'after');
                UPDATE cases SET hold_reason = NULL WHERE hold_reason IN ('waiting_parts', 'waiting_customer');

                -- a case is continued by one case at most (unique in DropLeftovers). The app cannot make two; if a race ever
                -- did, the first one keeps the link
                UPDATE cases AS c
                SET previous_case_id = NULL
                WHERE EXISTS (SELECT 1 FROM cases x WHERE x.previous_case_id = c.previous_case_id AND x.id < c.id);
                """);
    }
}
