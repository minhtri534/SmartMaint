using SmartMaint.Api.Entities.Maintenance;

namespace SmartMaint.Api.Modules.Maintenance;

/// <summary>
/// The fixed schedule of F2 (Leader 02/11), per asset row since 01/12: due days are its StartTime, StartTime + 1 period
/// of its trigger, + 2 periods... until its EndTime. Late work never moves them (fit for inspections and fire safety). A
/// work order is made LeadDays before its due day.
/// </summary>
public static class MaintenanceSchedule
{
    /// <summary>Due days are days in Vietnam.</summary>
    public static readonly TimeSpan Vietnam = TimeSpan.FromHours(7);

    public static DateOnly Today(TimeProvider clock) => DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(Vietnam).DateTime);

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
        foreach (var due in DueDays(asset, trigger))
        {
            return due;
        }

        return null;
    }

    /// <summary>
    /// The next due day already "in reach" (due − lead days ≤ today): the first one from today on. Days before today are
    /// skipped when a later one is in reach; else the latest of them is still made (the job did not run on its day).
    /// The job sets it as LastDueDate and asks again until there is none, so lead days longer than one period (daily, 3
    /// days ahead) skip no day.
    /// </summary>
    public static DateOnly? DueToGenerate(MaintenanceWorkOrderAsset asset, MaintenanceWorkOrderDetail trigger, DateOnly today)
    {
        DateOnly? missed = null;
        foreach (var due in DueDays(asset, trigger))
        {
            if (due > today.AddDays(trigger.LeadDays))
            {
                break;
            }

            if (due >= today)
            {
                return due;
            }

            missed = due;
        }

        return missed;
    }

    /// <summary>
    /// A plan that starts running (approved, resumed, extended) makes nothing for the days already gone: the next work
    /// order is for the first due day of the fixed schedule that is today or later. Returns how many days were skipped.
    /// </summary>
    public static int SkipBefore(MaintenanceWorkOrderAsset asset, MaintenanceWorkOrderDetail trigger, DateOnly today)
    {
        var gone = DueDays(asset, trigger).TakeWhile(due => due < today).ToList();
        if (gone.Count > 0)
        {
            asset.LastDueDate = gone[^1];
        }

        return gone.Count;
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

    /// <summary>
    /// The due days after the last work order, first to last. Always counted from the start day (StartTime + n periods),
    /// never from the last due day: a plan from the 31st is due on 28 Feb and then on 31 Mar again.
    /// </summary>
    private static IEnumerable<DateOnly> DueDays(MaintenanceWorkOrderAsset asset, MaintenanceWorkOrderDetail trigger)
    {
        for (var n = 0; ; n++)
        {
            var due = AddPeriods(asset.StartTime, n, trigger.Frequency, trigger.FrequencyType);
            if (asset.EndTime is { } end && due > end)
            {
                yield break;
            }

            if (asset.LastDueDate is null || due > asset.LastDueDate)
            {
                yield return due;
            }
        }
    }
}
