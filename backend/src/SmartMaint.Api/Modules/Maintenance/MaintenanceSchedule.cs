using SmartMaint.Api.Entities.Maintenance;

namespace SmartMaint.Api.Modules.Maintenance;

/// <summary>
/// The fixed schedule of F2 (Leader 02/11), per asset row since 01/12: due days are its StartTime, StartTime + 1 period
/// of its trigger, + 2 periods... until its EndTime. Late work never moves them (fit for inspections and fire safety). A
/// work order is made LeadDays before its due day.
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
        return InRange(next, asset);
    }

    /// <summary>
    /// The latest due day that is already "in reach" (due − lead days ≤ today), skipping older ones that were missed
    /// (e.g. while the plan was paused or past its end day): only one work order is made per asset per run.
    /// </summary>
    public static DateOnly? DueToGenerate(MaintenanceWorkOrderAsset asset, MaintenanceWorkOrderDetail trigger, DateOnly today)
    {
        DateOnly? found = null;
        for (var due = NextDue(asset, trigger); due is { } d && d.AddDays(-trigger.LeadDays) <= today; due = InRange(After(d, trigger), asset))
        {
            found = d;
        }

        return found;
    }

    /// <summary>
    /// Council 21/12, an asset that joins a plan by itself: the first due day of the plan's rhythm counted from
    /// <paramref name="from"/> (its install day, or today when unknown) that is not before <paramref name="notBefore"/>.
    /// Counted as from + n periods (not period after period) so month ends do not drift.
    /// </summary>
    public static DateOnly FirstDueFrom(DateOnly from, MaintenanceWorkOrderDetail trigger, DateOnly notBefore)
    {
        var periods = 1;
        var due = AddPeriods(from, periods, trigger.Frequency, trigger.FrequencyType);
        while (due < notBefore)
        {
            due = AddPeriods(from, ++periods, trigger.Frequency, trigger.FrequencyType);
        }

        return due;
    }

    /// <summary>Expired = every (still used) asset has an end day and none of them has a due day left.</summary>
    public static bool Expired(MaintenanceWorkOrderDetail trigger)
    {
        var used = trigger.Assets.Where(a => !a.Asset.IsRetired).ToList();
        return used.All(a => a.EndTime is not null && NextDue(a, trigger) is null);
    }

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

    private static DateOnly? InRange(DateOnly day, MaintenanceWorkOrderAsset asset) =>
        asset.EndTime is { } end && day > end ? null : day;
}
