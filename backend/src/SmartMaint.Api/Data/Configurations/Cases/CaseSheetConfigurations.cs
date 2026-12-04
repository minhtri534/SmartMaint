using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartMaint.Api.Data.Conventions;
using SmartMaint.Api.Entities.Cases;

namespace SmartMaint.Api.Data.Configurations.Cases;

internal sealed class CaseAlertConfiguration : IEntityTypeConfiguration<CaseAlert>
{
    public void Configure(EntityTypeBuilder<CaseAlert> builder)
    {
        builder.ToTable("case_alerts", t => t.HasEnumCheck<CaseAlertKind>("kind"));
        builder.HasKey(x => new { x.CaseId, x.Kind });
        builder.Property(x => x.Kind).HasEnumText();
        builder.HasOne(x => x.Case).WithMany(x => x.Alerts).HasForeignKey(x => x.CaseId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class CaseOutsideRequestConfiguration : IEntityTypeConfiguration<CaseOutsideRequest>
{
    public void Configure(EntityTypeBuilder<CaseOutsideRequest> builder)
    {
        builder.ToTable("case_outside_requests", t =>
        {
            t.HasCheckConstraint("ck_case_outside_requests_moment", "requested_at IS NOT NULL OR handed_over_at IS NOT NULL");
            t.HasCheckConstraint("ck_case_outside_requests_request",
                "requested_at IS NULL OR (description IS NOT NULL AND reason IS NOT NULL)");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityAlwaysColumn();
        builder.Property(x => x.Description).HasMaxLength(1000);
        builder.Property(x => x.Reason).HasMaxLength(1000);
        builder.HasOne(x => x.Case).WithMany(x => x.OutsideRequests).HasForeignKey(x => x.CaseId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.RequestedBy).WithMany().HasForeignKey(x => x.RequestedById).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.HandedOverBy).WithMany().HasForeignKey(x => x.HandedOverById).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.CaseId);
    }
}

internal sealed class CaseNotFixedReportConfiguration : IEntityTypeConfiguration<CaseNotFixedReport>
{
    public void Configure(EntityTypeBuilder<CaseNotFixedReport> builder)
    {
        builder.ToTable("case_not_fixed_reports", t =>
        {
            t.HasEnumCheck<NotFixedAnswer>("answer");
            t.HasCheckConstraint("ck_case_not_fixed_reports_answered", "(answer IS NULL) = (answered_at IS NULL)");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityAlwaysColumn();
        builder.Property(x => x.Reason).HasMaxLength(500);
        builder.Property(x => x.Answer).HasEnumText();
        builder.Property(x => x.AnswerNote).HasMaxLength(500);
        builder.HasOne(x => x.Case).WithMany(x => x.NotFixedReports).HasForeignKey(x => x.CaseId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.AnsweredBy).WithMany().HasForeignKey(x => x.AnsweredById).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.CaseId);
        // One open report per case at most.
        builder.HasIndex(x => x.CaseId, "OpenReport").IsUnique()
            .HasFilter("answer IS NULL").HasDatabaseName("ix_case_not_fixed_reports_open");
    }
}

internal sealed class IncidentReportConfiguration : IEntityTypeConfiguration<IncidentReport>
{
    public void Configure(EntityTypeBuilder<IncidentReport> builder)
    {
        builder.ToTable("incident_reports", t => t.HasEnumCheck<IncidentFollowUp>("follow_up"));
        builder.HasKey(x => x.CaseId);
        builder.Property(x => x.Damage).HasMaxLength(1000);
        builder.Property(x => x.Lessons).HasMaxLength(1000);
        builder.Property(x => x.FollowUp).HasEnumText();
        builder.HasOne(x => x.Case).WithOne(x => x.IncidentReport)
            .HasForeignKey<IncidentReport>(x => x.CaseId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.ReportedBy).WithMany().HasForeignKey(x => x.ReportedById).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CaseRatingConfiguration : IEntityTypeConfiguration<CaseRating>
{
    public void Configure(EntityTypeBuilder<CaseRating> builder)
    {
        builder.ToTable("case_ratings", t => t.HasCheckConstraint("ck_case_ratings_stars", "stars BETWEEN 1 AND 5"));
        builder.HasKey(x => x.CaseId);
        builder.Property(x => x.Comment).HasMaxLength(500);
        builder.HasOne(x => x.Case).WithOne(x => x.Rating)
            .HasForeignKey<CaseRating>(x => x.CaseId).OnDelete(DeleteBehavior.Cascade);
    }
}
