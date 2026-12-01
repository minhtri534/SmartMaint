using SmartMaint.Api.Entities.Maintenance;

namespace SmartMaint.Api.Modules.Maintenance;

/// <summary>
/// The fixed schedule of F2 (Leader 02/11), per trigger since 19/11: due days are StartDate, StartDate + 1 period,
/// + 2 periods... until the trigger's end day. Late work never moves them (fit for inspections and fire safety). A work
/// order is made LeadDays before its due day.
/// </summary>
public static class MaintenanceSchedule
{
    public static DateOnly AddPeriods(DateOnly day, int periods, int frequency, FrequencyUnit unit) => unit switch
    {
        FrequencyUnit.Day => day.AddDays(periods * frequency),
        FrequencyUnit.Week => day.AddDays(7 * periods * frequency),
        FrequencyUnit.Month => day.AddMonths(periods * frequency),
        FrequencyUnit.Year => day.AddYears(periods * frequency),
        _ => throw new ArgumentOutOfRangeException(nameof(unit)),
    };

    /// <summary>
    /// The next due day of an asset after its last work order (or its start day), or null after its end day. Since 01/12
    /// each asset row has its own start and end day (ERD: MaintenanceWorkOrderAssets.StartTime / EndTime).
    /// </summary>
    public static DateOnly? NextDue(MaintenanceWorkOrderAsset asset, MaintenanceWorkOrderDetail trigger)
    {
        var next = asset.LastDueDate is { } last ? After(last, trigger) : asset.StartTime;
        return InRange(next, asset, trigger);
    }

    /// <summary>
    /// The latest due day that is already "in reach" (due − lead days ≤ today), skipping older ones that were missed
    /// (e.g. while the plan was paused or past its end day): only one work order is made per asset per run.
    /// </summary>
    public static DateOnly? DueToGenerate(MaintenanceWorkOrderAsset asset, MaintenanceWorkOrderDetail trigger, DateOnly today)
    {
        DateOnly? found = null;
        for (var due = NextDue(asset, trigger); due is { } d && d.AddDays(-trigger.LeadDays) <= today; due = InRange(After(d, trigger), asset, trigger))
        {
            found = d;
        }

        return found;
    }

    /// <summary>Expired = every (still used) asset has an end day and none of them has a due day left.</summary>
    public static bool Expired(MaintenanceWorkOrderDetail trigger)
    {
        var used = trigger.Assets.Where(a => !a.Asset.IsRetired).ToList();
        return used.All(a => EndOf(a, trigger) is not null && NextDue(a, trigger) is null);
    }

    /// <summary>The asset row's last day (Leader 01/12: each row has one); old rows without one follow the trigger's.</summary>
    public static DateOnly? EndOf(MaintenanceWorkOrderAsset asset, MaintenanceWorkOrderDetail trigger) =>
        asset.EndTime ?? trigger.EndDate;

    /// <summary>Length of one period in days (months = 30), used for "recently repaired" (G3: 10% of the period, P04).</summary>
    public static int PeriodDays(MaintenanceWorkOrderDetail trigger) => trigger.FrequencyType switch
    {
        FrequencyUnit.Day => trigger.Frequency,
        FrequencyUnit.Week => 7 * trigger.Frequency,
        FrequencyUnit.Month => 30 * trigger.Frequency,
        _ => 365 * trigger.Frequency,
    };

    private static DateOnly After(DateOnly day, MaintenanceWorkOrderDetail trigger) =>
        AddPeriods(day, 1, trigger.Frequency, trigger.FrequencyType);

    private static DateOnly? InRange(DateOnly day, MaintenanceWorkOrderAsset asset, MaintenanceWorkOrderDetail trigger) =>
        EndOf(asset, trigger) is { } end && day > end ? null : day;
}
