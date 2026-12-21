using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Modules.Cases;
using SmartMaint.Api.Modules.Schedule.Dtos;

namespace SmartMaint.Api.Modules.Schedule;

/// <summary>
/// Council 21/12 (comment 7): the working week and how a job is placed on it. Working hours are 08:00-17:00 Vietnam time,
/// Monday to Saturday; slots start on the half hour. Nothing here is stored: busy time comes from the cases.
/// </summary>
internal static class ScheduleRules
{
    public static readonly TimeSpan Vietnam = TimeSpan.FromHours(7);
    public static readonly TimeOnly DayStart = new(8, 0);
    public static readonly TimeOnly DayEnd = new(17, 0);
    public static readonly TimeSpan Step = TimeSpan.FromMinutes(30);

    /// <summary>Shortest and longest job: half an hour, one working day.</summary>
    public static readonly TimeSpan MinJob = TimeSpan.FromMinutes(30);
    public static readonly TimeSpan MaxJob = DayEnd - DayStart;

    /// <summary>The length of a job when nothing says otherwise (the Leader: 2 h).</summary>
    public static readonly TimeSpan DefaultSuggestedJob = TimeSpan.FromHours(2);

    /// <summary>An emergency has no planned window: it holds the technician this long from when it started.</summary>
    public static readonly TimeSpan EmergencyLength = TimeSpan.FromHours(2);

    /// <summary>How far ahead free slots are looked for.</summary>
    public const int SearchDays = 14;

    /// <summary>Longest calendar range one call may ask for.</summary>
    public const int MaxRangeDays = 42;

    /// <summary>
    /// Statuses where the technician named on the case still has the job: the same list as the double-booking check
    /// (CaseService.EnsureTechnicianFreeAsync), so a suggested slot never clashes with it.
    /// </summary>
    public static readonly CaseStatus[] OpenStatuses =
    [
        CaseStatus.Approved, CaseStatus.Accepted, CaseStatus.InProgress, CaseStatus.OnHold, CaseStatus.Reopened,
    ];

    public static bool IsWorkingDay(DateOnly day) => day.DayOfWeek != DayOfWeek.Sunday;

    public static DateTimeOffset At(DateOnly day, TimeOnly time) => new(day.ToDateTime(time), Vietnam);

    public static DateOnly LocalDay(DateTimeOffset at) => DateOnly.FromDateTime(at.ToOffset(Vietnam).DateTime);

    /// <summary>The Monday of the week of <paramref name="day"/> (weeks start on Monday, as in Analytics).</summary>
    public static DateOnly WeekStart(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    /// <summary>The next half hour at or after <paramref name="at"/> (Vietnam is a whole number of hours from UTC).</summary>
    public static DateTimeOffset RoundUp(DateTimeOffset at)
    {
        var utc = at.ToUniversalTime();
        var rest = utc.Ticks % Step.Ticks;
        return rest == 0 ? utc : utc.AddTicks(Step.Ticks - rest);
    }

    /// <summary>A job of a technician, as read from the cases.</summary>
    internal sealed record Job(
        long Id,
        long TechnicianId,
        string Title,
        CaseStatus Status,
        bool Preventive,
        DateTimeOffset? PlannedStartAt,
        DateTimeOffset? PlannedEndAt,
        DateTimeOffset? StartedAt,
        DateTimeOffset? EmergencyAt,
        DateTimeOffset? AcknowledgedAt,
        DateTimeOffset? DueAt,
        DateTimeOffset SubmittedAt,
        decimal? EstimatedHours,
        long BuildingId)
    {
        public ScheduleBlockKind Kind =>
            EmergencyAt is not null ? ScheduleBlockKind.Emergency
            : Preventive ? ScheduleBlockKind.Preventive
            : ScheduleBlockKind.Repair;
    }

    /// <summary>Where a job sits on the calendar. Timed = false: on that day, time not set (counts hours, not slots).</summary>
    internal sealed record Placed(Job Job, DateTimeOffset Start, DateTimeOffset End, bool Timed);

    /// <summary>
    /// A planned job uses its window (no end: the one hour of the double-booking check). An emergency without one holds
    /// the technician from when it started. A preventive work order without one is shown on its due day. A started
    /// repair without one holds the hour from its start. Anything else is not on the calendar.
    /// </summary>
    public static Placed? Place(Job job)
    {
        if (job.PlannedStartAt is { } start)
        {
            var end = job.PlannedEndAt is { } e && e > start ? e : start + CaseService.DefaultJobLength;
            return new Placed(job, start, end, true);
        }

        if (job.EmergencyAt is not null)
        {
            var from = job.StartedAt ?? job.AcknowledgedAt ?? job.EmergencyAt.Value;
            return new Placed(job, from, from + EmergencyLength, true);
        }

        if (job.Preventive && job.DueAt is { } due)
        {
            var hours = Math.Clamp(job.EstimatedHours ?? (decimal)DefaultSuggestedJob.TotalHours, 0.5m, (decimal)MaxJob.TotalHours);
            var from = At(LocalDay(due), DayStart);
            return new Placed(job, from, from + TimeSpan.FromHours((double)hours), false);
        }

        return job.StartedAt is { } started ? new Placed(job, started, started + CaseService.DefaultJobLength, true) : null;
    }

    /// <summary>Hours of the placed jobs inside [from, to), to one decimal.</summary>
    public static decimal HoursWithin(IEnumerable<Placed> jobs, DateTimeOffset from, DateTimeOffset to)
    {
        var total = jobs.Sum(j =>
        {
            var start = j.Start > from ? j.Start : from;
            var end = j.End < to ? j.End : to;
            return end > start ? (end - start).TotalHours : 0;
        });
        return Math.Round((decimal)total, 1);
    }

    /// <summary>
    /// The first slot of <paramref name="length"/> on <paramref name="day"/> that starts at or after
    /// <paramref name="notBefore"/>, ends by 17:00 and overlaps no busy window (touching one is fine). Null when none.
    /// </summary>
    public static DateTimeOffset? FirstFree(
        DateOnly day, DateTimeOffset notBefore, TimeSpan length, IReadOnlyList<(DateTimeOffset Start, DateTimeOffset End)> busy)
    {
        if (!IsWorkingDay(day))
        {
            return null;
        }

        var open = At(day, DayStart);
        var close = At(day, DayEnd);
        var at = RoundUp(notBefore > open ? notBefore : open);
        while (at + length <= close)
        {
            var end = at + length;
            var clash = busy.Where(b => b.Start < end && b.End > at).Select(b => b.End).DefaultIfEmpty().Max();
            if (clash == default)
            {
                return at;
            }

            at = RoundUp(clash);
        }

        return null;
    }
}
