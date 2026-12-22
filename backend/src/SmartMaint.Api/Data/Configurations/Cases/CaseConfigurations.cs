using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartMaint.Api.Data.Conventions;
using SmartMaint.Api.Entities.Cases;

namespace SmartMaint.Api.Data.Configurations.Cases;

internal sealed class PriorityLevelConfiguration : IEntityTypeConfiguration<PriorityLevel>
{
    public void Configure(EntityTypeBuilder<PriorityLevel> builder)
    {
        builder.ToTable("priority_levels", t =>
        {
            t.HasEnumCheck<CasePriority>("code");
            t.HasCheckConstraint("ck_priority_levels_sla_hours", "sla_hours > 0");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityAlwaysColumn();
        builder.Property(x => x.Code).HasEnumText();
        builder.Property(x => x.Name).HasMaxLength(50);
        builder.Property(x => x.Description).HasMaxLength(300);
        builder.HasIndex(x => x.Code).IsUnique();
    }
}

internal sealed class CaseCategoryConfiguration : IEntityTypeConfiguration<CaseCategory>
{
    public void Configure(EntityTypeBuilder<CaseCategory> builder)
    {
        builder.ToTable("case_categories");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityAlwaysColumn();
        builder.Property(x => x.GroupName).HasMaxLength(60);
        builder.Property(x => x.Name).HasMaxLength(100);
        builder.Property(x => x.Description).HasMaxLength(300);
        builder.HasOne(x => x.AssetType).WithMany().HasForeignKey(x => x.AssetTypeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.GroupName, x.Name }).IsUnique();
    }
}

internal sealed class CaseConfiguration : IEntityTypeConfiguration<Case>
{
    public void Configure(EntityTypeBuilder<Case> builder)
    {
        builder.ToTable("cases", t =>
        {
            t.HasEnumCheck<HoldReason>("hold_reason");
            t.HasCheckConstraint("ck_cases_planned_window",
                "planned_start_at IS NULL OR planned_end_at IS NULL OR planned_end_at > planned_start_at");
            t.HasCheckConstraint("ck_cases_actual_completion_hours",
                "actual_completion_hours IS NULL OR actual_completion_hours > 0");
            t.HasCheckConstraint("ck_cases_previous_case", "previous_case_id <> id");
            t.HasCheckConstraint("ck_cases_merged_into_case", "merged_into_case_id <> id");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityAlwaysColumn();

        builder.Property(x => x.Title).HasMaxLength(120);
        builder.Property(x => x.Description).HasMaxLength(2000);
        builder.HasLookup(x => x.Status, "status_id");
        builder.Property(x => x.HoldReason).HasEnumText();
        builder.Property(x => x.ActualCompletionHours).HasPrecision(6, 2);

        builder.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.RequestingCustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Room).WithMany().HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Asset).WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Priority).WithMany().HasForeignKey(x => x.PriorityLevelId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Staff).WithMany().HasForeignKey(x => x.StaffId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Technician).WithMany().HasForeignKey(x => x.AssignedTechnicianId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.TriggerWorkOrder).WithMany().HasForeignKey(x => x.TriggerWorkOrderId)
            .HasConstraintName("fk_cases_maintenance_triggers_trigger_work_order_id").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.MergedInto).WithMany().HasForeignKey(x => x.MergedIntoCaseId).OnDelete(DeleteBehavior.Restrict);
        // One to one (unique index): a case is continued by one case at most.
        builder.HasOne(x => x.PreviousCase).WithOne(x => x.NextCase)
            .HasForeignKey<Case>(x => x.PreviousCaseId).OnDelete(DeleteBehavior.Restrict);
        builder.Ignore(x => x.IsPreventive);
        builder.Ignore(x => x.LatestOutsideRequest);
        builder.Ignore(x => x.OpenNotFixedReport);

        builder.HasIndex(x => x.RequestingCustomerId);
        builder.HasIndex(x => x.AssignedTechnicianId);
        builder.HasIndex(x => x.RoomId);
        builder.HasIndex(x => x.SubmittedAt);
        builder.HasIndex(x => x.MergedIntoCaseId);

        // F2: one work order per trigger, asset and due day, even when two runs overlap. A case that continues another one
        // (change of technician) keeps the same due day, so it is left out.
        builder.HasIndex(x => x.TriggerWorkOrderId);
        builder.HasIndex(x => new { x.TriggerWorkOrderId, x.AssetId, x.PlanDueDate })
            .HasDatabaseName("ux_cases_trigger_asset_plan_due_date").IsUnique()
            .HasFilter("plan_due_date IS NOT NULL AND previous_case_id IS NULL");
    }
}

internal sealed class CaseImageConfiguration : IEntityTypeConfiguration<CaseImage>
{
    public void Configure(EntityTypeBuilder<CaseImage> builder)
    {
        builder.ToTable("case_images", t => t.HasEnumCheck<CaseImageKind>("kind"));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityAlwaysColumn();
        builder.Property(x => x.Kind).HasEnumText();
        builder.Property(x => x.Image).HasMaxLength(300);
        builder.HasOne(x => x.Case).WithMany(x => x.Images).HasForeignKey(x => x.CaseId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => x.CaseId);
    }
}

internal sealed class CaseStatusHistoryConfiguration : IEntityTypeConfiguration<CaseStatusHistory>
{
    public void Configure(EntityTypeBuilder<CaseStatusHistory> builder)
    {
        builder.ToTable("case_status_history", t => t.HasEnumCheck<CaseEventType>("event_type"));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityAlwaysColumn();
        builder.HasLookup(x => x.NewStatus, "new_status_id");
        builder.Property(x => x.EventType).HasEnumText().HasDefaultValue(CaseEventType.StatusChange);
        builder.Property(x => x.Reason).HasMaxLength(600);
        builder.HasOne(x => x.Case).WithMany(x => x.History).HasForeignKey(x => x.CaseId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.ChangedBy).WithMany().HasForeignKey(x => x.ChangedById).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.CaseId);
    }
}

internal sealed class CostConfiguration : IEntityTypeConfiguration<Cost>
{
    public void Configure(EntityTypeBuilder<Cost> builder)
    {
        builder.ToTable("costs", t =>
        {
            t.HasEnumCheck<CostKind>("kind");
            t.HasCheckConstraint("ck_costs_amount", "amount >= 0");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityAlwaysColumn();
        builder.Property(x => x.Kind).HasEnumText().HasDefaultValue(CostKind.Other);
        builder.Property(x => x.Name).HasMaxLength(150);
        builder.Property(x => x.Description).HasMaxLength(300);
        builder.Property(x => x.Amount).HasPrecision(14, 2);
        builder.Property(x => x.ReceiptCode).HasMaxLength(100);
        builder.Property(x => x.ReceiptImage).HasMaxLength(300);
        builder.HasOne(x => x.Case).WithMany(x => x.Costs).HasForeignKey(x => x.CaseId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.AddedBy).WithMany().HasForeignKey(x => x.AddedById).OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(x => x.CaseId);
    }
}

internal sealed class CaseFollowerConfiguration : IEntityTypeConfiguration<CaseFollower>
{
    public void Configure(EntityTypeBuilder<CaseFollower> builder)
    {
        builder.ToTable("case_followers");
        builder.HasKey(x => new { x.CaseId, x.CustomerId });
        builder.HasOne(x => x.Case).WithMany(x => x.Followers).HasForeignKey(x => x.CaseId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.CustomerId);
    }
}

internal sealed class TechnicianRejectionConfiguration : IEntityTypeConfiguration<TechnicianRejection>
{
    public void Configure(EntityTypeBuilder<TechnicianRejection> builder)
    {
        builder.ToTable("technician_rejections");
        builder.HasKey(x => new { x.CaseId, x.TechnicianId, x.RejectedAt });
        builder.Property(x => x.Reason).HasMaxLength(600);
        builder.HasOne(x => x.Case).WithMany(x => x.Rejections).HasForeignKey(x => x.CaseId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Technician).WithMany().HasForeignKey(x => x.TechnicianId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.TechnicianId);
    }
}
