using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartMaint.Api.Data.Conventions;
using SmartMaint.Api.Entities.Maintenance;

namespace SmartMaint.Api.Data.Configurations.Maintenance;

internal sealed class CaseChecklistConfiguration : IEntityTypeConfiguration<CaseChecklist>
{
    public void Configure(EntityTypeBuilder<CaseChecklist> builder)
    {
        builder.ToTable("case_checklists");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityAlwaysColumn();
        builder.Property(x => x.Name).HasMaxLength(120);
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.HasIndex(x => x.Name).IsUnique();
    }
}

internal sealed class ChecklistTaskConfiguration : IEntityTypeConfiguration<ChecklistTask>
{
    public void Configure(EntityTypeBuilder<ChecklistTask> builder)
    {
        builder.ToTable("checklist_tasks");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityAlwaysColumn();
        builder.Property(x => x.Name).HasMaxLength(200);
        builder.HasOne(x => x.Checklist).WithMany(x => x.Tasks).HasForeignKey(x => x.ChecklistId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class MaintenanceTriggerConfiguration : IEntityTypeConfiguration<MaintenanceTrigger>
{
    public void Configure(EntityTypeBuilder<MaintenanceTrigger> builder)
    {
        // Table renamed 10/12 (ERD of 09/12): this is the plan, its schedules are in maintenance_triggers.
        builder.ToTable("maintenance_plans", t =>
            t.HasCheckConstraint("ck_maintenance_plans_dates", "end_date IS NULL OR end_date >= start_date"));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityAlwaysColumn();
        builder.HasLookup(x => x.Status, "status_id");
        builder.Property(x => x.RejectReason).HasMaxLength(500);
        builder.Property(x => x.Name).HasMaxLength(120);
        builder.Property(x => x.Description).HasMaxLength(500);
        // On by default (council 21/12); true is the "not set" value so an explicit false is still written.
        builder.Property(x => x.AutoAddAssets).HasDefaultValue(true).HasSentinel(true);
        builder.HasOne(x => x.Staff).WithMany().HasForeignKey(x => x.StaffId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ApprovingManager).WithMany().HasForeignKey(x => x.ApprovingManagerId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class MaintenanceWorkOrderDetailConfiguration : IEntityTypeConfiguration<MaintenanceWorkOrderDetail>
{
    public void Configure(EntityTypeBuilder<MaintenanceWorkOrderDetail> builder)
    {
        // Table renamed 10/12 (ERD of 09/12): one trigger (schedule) of a plan, was maintenance_work_order_details.
        builder.ToTable("maintenance_triggers", t =>
        {
            t.HasCheckConstraint("ck_maintenance_triggers_estimated_hours", "estimated_hours IS NULL OR estimated_hours > 0");
            t.HasCheckConstraint("ck_maintenance_triggers_frequency", "frequency > 0");
            t.HasCheckConstraint("ck_maintenance_triggers_lead_days", "lead_days >= 0");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityAlwaysColumn();
        builder.Property(x => x.EstimatedHours).HasPrecision(6, 2);
        // Defaults so rows written by the code deployed before 19/11 still save; the migration fills the old rows.
        builder.Property(x => x.Frequency).HasDefaultValue(1);
        builder.HasLookup(x => x.FrequencyType, "frequency_type_id");
        builder.Property(x => x.FrequencyType).HasDefaultValue(FrequencyUnit.Month);
        // 0 days ahead is a real value: only -1 (never set by the code) falls back to the default
        builder.Property(x => x.LeadDays).HasDefaultValue(3).HasSentinel(-1);
        builder.Property(x => x.TriggerId).HasColumnName("plan_id");
        builder.HasIndex(x => x.TriggerId).HasDatabaseName("ix_maintenance_triggers_plan_id");
        builder.HasOne(x => x.Trigger).WithMany(x => x.Details).HasForeignKey(x => x.TriggerId)
            .HasConstraintName("fk_maintenance_triggers_maintenance_plans_plan_id").OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.AssetType).WithMany().HasForeignKey(x => x.AssetTypeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Checklist).WithMany().HasForeignKey(x => x.ChecklistId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.PriorityLevel).WithMany().HasForeignKey(x => x.PriorityLevelId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class MaintenanceWorkOrderAssetConfiguration : IEntityTypeConfiguration<MaintenanceWorkOrderAsset>
{
    public void Configure(EntityTypeBuilder<MaintenanceWorkOrderAsset> builder)
    {
        builder.ToTable("maintenance_work_order_assets");
        // ERD review #15: the pair (detail, asset) is the key.
        builder.HasKey(x => new { x.WorkOrderDetailId, x.AssetId });
        builder.Property(x => x.WorkOrderDetailId).HasColumnName("trigger_id");
        builder.HasOne(x => x.WorkOrderDetail).WithMany(x => x.Assets).HasForeignKey(x => x.WorkOrderDetailId)
            .HasConstraintName("fk_maintenance_work_order_assets_maintenance_triggers_trigger").OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Asset).WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Technician).WithMany().HasForeignKey(x => x.TechnicianId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CaseTaskConfiguration : IEntityTypeConfiguration<CaseTask>
{
    public void Configure(EntityTypeBuilder<CaseTask> builder)
    {
        builder.ToTable("case_tasks", t =>
        {
            t.HasEnumCheck<TaskDoneBy>("done_by");
            t.HasCheckConstraint("ck_case_tasks_done", "(done_by IS NULL) = (done_at IS NULL)");
            t.HasCheckConstraint("ck_case_tasks_repair_case", "repair_case_id <> case_id");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityAlwaysColumn();
        builder.Property(x => x.Name).HasMaxLength(200);
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.HasLookup(x => x.Status, "status_id");
        builder.Property(x => x.DoneBy).HasEnumText();
        builder.HasOne(x => x.Case).WithMany(x => x.Tasks).HasForeignKey(x => x.CaseId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.RepairCase).WithMany().HasForeignKey(x => x.RepairCaseId).OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(x => x.CaseId);
        // A repair case is made from one failed item.
        builder.HasIndex(x => x.RepairCaseId).IsUnique();
    }
}

internal sealed class TaskNoteConfiguration : IEntityTypeConfiguration<TaskNote>
{
    public void Configure(EntityTypeBuilder<TaskNote> builder)
    {
        builder.ToTable("task_notes");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityAlwaysColumn();
        builder.Property(x => x.Note).HasMaxLength(1000);
        builder.HasOne(x => x.Task).WithMany(x => x.Notes).HasForeignKey(x => x.TaskId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class TaskImageConfiguration : IEntityTypeConfiguration<TaskImage>
{
    public void Configure(EntityTypeBuilder<TaskImage> builder)
    {
        builder.ToTable("task_images");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityAlwaysColumn();
        builder.Property(x => x.Image).HasMaxLength(300);
        builder.Property(x => x.Notes).HasMaxLength(500);
        builder.HasOne(x => x.Task).WithMany(x => x.Images).HasForeignKey(x => x.TaskId).OnDelete(DeleteBehavior.Cascade);
    }
}
