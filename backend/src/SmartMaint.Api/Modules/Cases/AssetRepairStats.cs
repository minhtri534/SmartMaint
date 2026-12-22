using Microsoft.EntityFrameworkCore;
using SmartMaint.Api.Data;
using SmartMaint.Api.Entities.Cases;

namespace SmartMaint.Api.Modules.Cases;

/// <summary>
/// How often an asset broke (F1 "frequent failure" flag, F5 decision board). A repair = an incident on the asset:
/// not a preventive work order, not a repeat of another case, not rejected or cancelled. A job given to another
/// technician goes on in a new case: together they are one repair.
/// </summary>
public static class AssetRepairStats
{
    /// <summary>From this many repairs in 12 months an asset "fails often" (F1, F5).</summary>
    public const int FrequentFailureThreshold = 3;

    public static readonly TimeSpan Window = TimeSpan.FromDays(365);

    public static Task<int> RepairsSinceAsync(AppDbContext db, long assetId, DateTimeOffset since, CancellationToken cancellationToken) =>
        db.Cases.AsNoTracking().CountAsync(c =>
            c.AssetId == assetId && c.TriggerWorkOrderId == null && c.MergedIntoCaseId == null
            && !db.Cases.Any(next => next.PreviousCaseId == c.Id)
            && c.Status != CaseStatus.Rejected && c.Status != CaseStatus.Cancelled && c.SubmittedAt >= since,
            cancellationToken);
}
