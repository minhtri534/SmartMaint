using Microsoft.EntityFrameworkCore;
using SmartMaint.Api.Common.Storage;
using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Modules.Cases.Dtos;

namespace SmartMaint.Api.Modules.Cases;

/// <summary>
/// F5 repair or replace (docs/flows/F5_Sua_Hay_Thay, Leader 02/11). The technician asks for the staff's decision with an
/// assessment; the staff decides. Meeting 07/11: the outside party is agreed outside the system: the staff only presses
/// "Hand to an outside party" (CaseService.WorkOrder.cs) and marks the tasks it does; nothing about the party is recorded.
/// </summary>
internal sealed partial class CaseService
{
    // ----- technician -------------------------------------------------------------------------------------------

    /// <summary>
    /// Meeting 07/11 (replaces the assessment): the technician asks the staff to hand the job to an outside party —
    /// description, reason and photos (case_outside_requests and the "assessment" photos). On Hold, clock stopped.
    /// </summary>
    public Task<CaseDetailResponse> RequestDecisionAsync(long id, RequestDecisionRequest request, CancellationToken cancellationToken) =>
        ActAsync(id, CaseAction.RequestDecision, async (c, now) =>
        {
            StopClock(c, now);
            var asked = new CaseOutsideRequest
            {
                RequestedById = currentUser.Id,
                Description = request.Description.Trim(),
                Reason = request.Reason.Trim(),
                RequestedAt = now,
            };
            c.OutsideRequests.Add(asked);
            c.HoldReason = HoldReason.WaitingStaffDecision;
            await AddPhotosAsync(c, CaseImageKind.Assessment, request.Photos, cancellationToken);

            notifications.Send(
                c.StaffId is { } s ? [s] : await StaffOfBuildingAsync(c.Room.Floor.BuildingId, cancellationToken),
                $"{c.Technician?.FullName} asks to hand {Case.CodeOf(c.Id)} \"{c.Title}\" to an outside party: {asked.Reason}",
                c.Id);
            return $"{CaseHistoryTags.NeedsDecision}: {asked.Reason}";
        }, cancellationToken, CaseEventType.OutsideRequested);

    /// <summary>
    /// The staff hands the job to an outside party: the answer to the technician's request when the case waits for it,
    /// otherwise a row of its own. Reads HoldReason, so call it before changing that.
    /// </summary>
    private void HandOver(Case c, DateTimeOffset now)
    {
        var asked = c.HoldReason == HoldReason.WaitingStaffDecision ? c.LatestOutsideRequest : null;
        if (asked is null)
        {
            asked = new CaseOutsideRequest();
            c.OutsideRequests.Add(asked);
        }

        asked.HandedOverById = currentUser.Id;
        asked.HandedOverAt = now;
    }

    // ----- decision board ---------------------------------------------------------------------------------------

    /// <summary>Step ③ facts for the staff (G4, G5). Only for a case on an asset whose technician asked for an outside party.</summary>
    private async Task<DecisionInfoResponse?> DecisionInfoAsync(Case c, CancellationToken cancellationToken)
    {
        if (c.AssetId is not { } assetId || c.LatestOutsideRequest is null)
        {
            return null;
        }

        var asset = await db.Assets.AsNoTracking().Include(a => a.Manufacturer)
            .SingleAsync(a => a.Id == assetId, cancellationToken);
        var now = clock.GetUtcNow();
        var since = now - AssetRepairStats.Window;
        var repairs = await AssetRepairStats.RepairsSinceAsync(db, assetId, since, cancellationToken);
        var reopens = await db.CaseStatusHistory.AsNoTracking()
            .CountAsync(h => h.Case.AssetId == assetId && h.NewStatus == CaseStatus.Reopened && h.ChangedAt >= since, cancellationToken);
        // The ERD has no install date: the age counts from when the asset was registered.
        var age = Math.Round((decimal)(now - asset.CreatedAt).TotalDays / 365.25m, 1);
        var today = DateOnly.FromDateTime(now.ToOffset(TimeSpan.FromHours(7)).DateTime);
        var underWarranty = asset.WarrantyEndDate >= today;

        var reasons = new List<string>();
        if (underWarranty)
        {
            reasons.Add($"Under warranty until {asset.WarrantyEndDate:yyyy-MM-dd}: send it to the manufacturer first.");
        }

        if (asset.HasCopyright)
        {
            reasons.Add("Only the manufacturer may service this asset.");
        }

        if (repairs >= AssetRepairStats.FrequentFailureThreshold)
        {
            reasons.Add($"{repairs} repairs in the last 12 months.");
        }

        return new DecisionInfoResponse(
            repairs, reopens, age, asset.WarrantyEndDate, underWarranty, asset.Manufacturer?.Name, asset.Manufacturer?.PhoneNumber,
            SuggestReplace: !underWarranty && repairs >= AssetRepairStats.FrequentFailureThreshold, reasons);
    }
}
