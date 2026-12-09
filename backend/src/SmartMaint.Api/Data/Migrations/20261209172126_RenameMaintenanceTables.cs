using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace SmartMaint.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class RenameMaintenanceTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Names only: the tables keep their rows, the code keeps its class names (ERD of 09/12).
            migrationBuilder.Sql("""
                ALTER TABLE maintenance_triggers RENAME TO maintenance_plans;
                ALTER SEQUENCE maintenance_triggers_id_seq RENAME TO maintenance_plans_id_seq;
                ALTER TABLE maintenance_plans RENAME CONSTRAINT pk_maintenance_triggers TO pk_maintenance_plans;
                ALTER TABLE maintenance_plans RENAME CONSTRAINT ck_maintenance_triggers_dates TO ck_maintenance_plans_dates;
                ALTER TABLE maintenance_plans RENAME CONSTRAINT fk_maintenance_triggers_managers_approving_manager_id TO fk_maintenance_plans_managers_approving_manager_id;
                ALTER TABLE maintenance_plans RENAME CONSTRAINT fk_maintenance_triggers_staff_staff_id TO fk_maintenance_plans_staff_staff_id;
                ALTER TABLE maintenance_plans RENAME CONSTRAINT fk_maintenance_triggers_trigger_statuses_status_id TO fk_maintenance_plans_trigger_statuses_status_id;
                ALTER INDEX ix_maintenance_triggers_approving_manager_id RENAME TO ix_maintenance_plans_approving_manager_id;
                ALTER INDEX ix_maintenance_triggers_staff_id RENAME TO ix_maintenance_plans_staff_id;
                ALTER INDEX ix_maintenance_triggers_status_id RENAME TO ix_maintenance_plans_status_id;
                ALTER TABLE maintenance_work_order_details RENAME TO maintenance_triggers;
                ALTER SEQUENCE maintenance_work_order_details_id_seq RENAME TO maintenance_triggers_id_seq;
                ALTER TABLE maintenance_triggers RENAME COLUMN trigger_id TO plan_id;
                ALTER TABLE maintenance_triggers RENAME CONSTRAINT pk_maintenance_work_order_details TO pk_maintenance_triggers;
                ALTER TABLE maintenance_triggers RENAME CONSTRAINT ck_maintenance_work_order_details_estimated_hours TO ck_maintenance_triggers_estimated_hours;
                ALTER TABLE maintenance_triggers RENAME CONSTRAINT ck_maintenance_work_order_details_frequency TO ck_maintenance_triggers_frequency;
                ALTER TABLE maintenance_triggers RENAME CONSTRAINT ck_maintenance_work_order_details_lead_days TO ck_maintenance_triggers_lead_days;
                ALTER TABLE maintenance_triggers RENAME CONSTRAINT fk_maintenance_work_order_details_asset_types_asset_type_id TO fk_maintenance_triggers_asset_types_asset_type_id;
                ALTER TABLE maintenance_triggers RENAME CONSTRAINT fk_maintenance_work_order_details_case_checklists_checklist_id TO fk_maintenance_triggers_case_checklists_checklist_id;
                ALTER TABLE maintenance_triggers RENAME CONSTRAINT fk_maintenance_work_order_details_frequency_types_frequency_ty TO fk_maintenance_triggers_frequency_types_frequency_type_id;
                ALTER TABLE maintenance_triggers RENAME CONSTRAINT fk_maintenance_work_order_details_maintenance_triggers_trigger TO fk_maintenance_triggers_maintenance_plans_plan_id;
                ALTER TABLE maintenance_triggers RENAME CONSTRAINT fk_maintenance_work_order_details_priority_levels_priority_lev TO fk_maintenance_triggers_priority_levels_priority_level_id;
                ALTER INDEX ix_maintenance_work_order_details_asset_type_id RENAME TO ix_maintenance_triggers_asset_type_id;
                ALTER INDEX ix_maintenance_work_order_details_checklist_id RENAME TO ix_maintenance_triggers_checklist_id;
                ALTER INDEX ix_maintenance_work_order_details_frequency_type_id RENAME TO ix_maintenance_triggers_frequency_type_id;
                ALTER INDEX ix_maintenance_work_order_details_priority_level_id RENAME TO ix_maintenance_triggers_priority_level_id;
                ALTER INDEX ix_maintenance_work_order_details_trigger_id RENAME TO ix_maintenance_triggers_plan_id;
                ALTER TABLE maintenance_work_order_assets RENAME COLUMN work_order_detail_id TO trigger_id;
                ALTER TABLE maintenance_work_order_assets RENAME CONSTRAINT fk_maintenance_work_order_assets_maintenance_work_order_detail TO fk_maintenance_work_order_assets_maintenance_triggers_trigger;
                ALTER TABLE cases RENAME CONSTRAINT fk_cases_maintenance_work_order_details_trigger_work_order_id TO fk_cases_maintenance_triggers_trigger_work_order_id;
                """);

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE cases RENAME CONSTRAINT fk_cases_maintenance_triggers_trigger_work_order_id TO fk_cases_maintenance_work_order_details_trigger_work_order_id;
                ALTER TABLE maintenance_work_order_assets RENAME CONSTRAINT fk_maintenance_work_order_assets_maintenance_triggers_trigger TO fk_maintenance_work_order_assets_maintenance_work_order_detail;
                ALTER TABLE maintenance_work_order_assets RENAME COLUMN trigger_id TO work_order_detail_id;
                ALTER INDEX ix_maintenance_triggers_plan_id RENAME TO ix_maintenance_work_order_details_trigger_id;
                ALTER INDEX ix_maintenance_triggers_priority_level_id RENAME TO ix_maintenance_work_order_details_priority_level_id;
                ALTER INDEX ix_maintenance_triggers_frequency_type_id RENAME TO ix_maintenance_work_order_details_frequency_type_id;
                ALTER INDEX ix_maintenance_triggers_checklist_id RENAME TO ix_maintenance_work_order_details_checklist_id;
                ALTER INDEX ix_maintenance_triggers_asset_type_id RENAME TO ix_maintenance_work_order_details_asset_type_id;
                ALTER TABLE maintenance_triggers RENAME CONSTRAINT fk_maintenance_triggers_priority_levels_priority_level_id TO fk_maintenance_work_order_details_priority_levels_priority_lev;
                ALTER TABLE maintenance_triggers RENAME CONSTRAINT fk_maintenance_triggers_maintenance_plans_plan_id TO fk_maintenance_work_order_details_maintenance_triggers_trigger;
                ALTER TABLE maintenance_triggers RENAME CONSTRAINT fk_maintenance_triggers_frequency_types_frequency_type_id TO fk_maintenance_work_order_details_frequency_types_frequency_ty;
                ALTER TABLE maintenance_triggers RENAME CONSTRAINT fk_maintenance_triggers_case_checklists_checklist_id TO fk_maintenance_work_order_details_case_checklists_checklist_id;
                ALTER TABLE maintenance_triggers RENAME CONSTRAINT fk_maintenance_triggers_asset_types_asset_type_id TO fk_maintenance_work_order_details_asset_types_asset_type_id;
                ALTER TABLE maintenance_triggers RENAME CONSTRAINT ck_maintenance_triggers_lead_days TO ck_maintenance_work_order_details_lead_days;
                ALTER TABLE maintenance_triggers RENAME CONSTRAINT ck_maintenance_triggers_frequency TO ck_maintenance_work_order_details_frequency;
                ALTER TABLE maintenance_triggers RENAME CONSTRAINT ck_maintenance_triggers_estimated_hours TO ck_maintenance_work_order_details_estimated_hours;
                ALTER TABLE maintenance_triggers RENAME CONSTRAINT pk_maintenance_triggers TO pk_maintenance_work_order_details;
                ALTER TABLE maintenance_triggers RENAME COLUMN plan_id TO trigger_id;
                ALTER SEQUENCE maintenance_triggers_id_seq RENAME TO maintenance_work_order_details_id_seq;
                ALTER TABLE maintenance_triggers RENAME TO maintenance_work_order_details;
                ALTER INDEX ix_maintenance_plans_status_id RENAME TO ix_maintenance_triggers_status_id;
                ALTER INDEX ix_maintenance_plans_staff_id RENAME TO ix_maintenance_triggers_staff_id;
                ALTER INDEX ix_maintenance_plans_approving_manager_id RENAME TO ix_maintenance_triggers_approving_manager_id;
                ALTER TABLE maintenance_plans RENAME CONSTRAINT fk_maintenance_plans_trigger_statuses_status_id TO fk_maintenance_triggers_trigger_statuses_status_id;
                ALTER TABLE maintenance_plans RENAME CONSTRAINT fk_maintenance_plans_staff_staff_id TO fk_maintenance_triggers_staff_staff_id;
                ALTER TABLE maintenance_plans RENAME CONSTRAINT fk_maintenance_plans_managers_approving_manager_id TO fk_maintenance_triggers_managers_approving_manager_id;
                ALTER TABLE maintenance_plans RENAME CONSTRAINT ck_maintenance_plans_dates TO ck_maintenance_triggers_dates;
                ALTER TABLE maintenance_plans RENAME CONSTRAINT pk_maintenance_plans TO pk_maintenance_triggers;
                ALTER SEQUENCE maintenance_plans_id_seq RENAME TO maintenance_triggers_id_seq;
                ALTER TABLE maintenance_plans RENAME TO maintenance_triggers;
                """);

        }
    }
}
