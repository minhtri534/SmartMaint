using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SmartMaint.Api.Common.Security;
using SmartMaint.Api.Data;
using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Modules.Catalog;
using SmartMaint.Api.Modules.Schedule.Dtos;
using static SmartMaint.Api.Modules.Schedule.ScheduleRules;

namespace SmartMaint.Api.Modules.Schedule;

internal sealed class ScheduleService(AppDbContext db, ICurrentUser currentUser, TimeProvider clock) : IScheduleService
{
    /// <summary>How many technicians (or slots of one technician) a suggestion gives.</summary>
    public const int MaxSuggestions = 3;

    public async Task<ScheduleResponse> GetAsync(ScheduleQuery query, CancellationToken cancellationToken)
    {
        if (query.To < query.From || query.To.DayNumber - query.From.DayNumber + 1 > MaxRangeDays)
        {
            throw ScheduleErrors.InvalidRange();
        }

        var only = query.TechnicianId;
        if (currentUser.Role == UserRole.Technician)
        {
            if (only is not null && only != currentUser.Id)
            {
                throw ScheduleErrors.OwnScheduleOnly();
            }

            only = currentUser.Id;
        }

        var technicians = await TechniciansAsync(only, cancellationToken);
        if (only is not null && technicians.Count == 0)
        {
            throw ScheduleErrors.TechnicianNotFound();
        }

        var buildings = await MyBuildingsAsync(cancellationToken);
        var from = At(query.From, TimeOnly.MinValue);
        var to = At(query.To.AddDays(1), TimeOnly.MinValue);
        var placed = (await JobsAsync(technicians.Select(t => t.Id).ToList(), null, cancellationToken))
            .Select(Place)
            .OfType<Placed>()
            .Where(p => p.Start < to && p.End > from)
            .ToList();

        var rows = technicians
            .Select(t =>
            {
                var mine = placed.Where(p => p.Job.TechnicianId == t.Id).OrderBy(p => p.Start).ThenBy(p => p.Job.Id).ToList();
                var blocks = mine
                    .Select(p =>
                    {
                        var visible = currentUser.Role == UserRole.Technician || buildings.Contains(p.Job.BuildingId);
                        return new ScheduleBlockResponse(
                            p.Job.Id, Case.CodeOf(p.Job.Id), visible ? p.Job.Title : null, p.Job.Kind, p.Job.Status,
                            p.Start.ToUniversalTime(), p.End.ToUniversalTime(), p.Timed, visible);
                    })
                    .ToList();
                return new TechnicianScheduleResponse(
                    t.Id, t.FullName, t.Specialties.Select(s => s.Specialty.Name).Order(StringComparer.CurrentCulture).ToList(), HoursWithin(mine, from, to), blocks);
            })
            .ToList();
        return new ScheduleResponse(query.From, query.To, rows);
    }

    public async Task<SlotSuggestionsResponse> SuggestAsync(SlotSuggestionRequest request, CancellationToken cancellationToken)
    {
        if (request.CaseId is null && request.BuildingId is null)
        {
            throw ScheduleErrors.PlaceRequired();
        }

        var buildings = await MyBuildingsAsync(cancellationToken);
        TimeSpan? caseLength = null;
        IReadOnlySet<string> work = new HashSet<string>();
        if (request.CaseId is { } caseId)
        {
            var job = await db.Cases.AsNoTracking()
                .Where(c => c.Id == caseId && buildings.Contains(c.Room.Floor.BuildingId))
                .Select(c => new { c.PlannedStartAt, c.PlannedEndAt })
                .SingleOrDefaultAsync(cancellationToken)
                ?? throw ScheduleErrors.CaseNotFound();
            if (job is { PlannedStartAt: { } start, PlannedEndAt: { } end } && end > start)
            {
                caseLength = end - start;
            }

            work = await TechnicianOptions.WorkWordsAsync(db, caseId, buildings.ToList(), cancellationToken);
        }
        else if (!buildings.Contains(request.BuildingId!.Value))
        {
            throw ScheduleErrors.BuildingNotFound();
        }

        var length = request.DurationHours is { } hours
            ? TimeSpan.FromHours((double)hours)
            : caseLength is { } planned && planned >= MinJob && planned <= MaxJob ? planned : DefaultSuggestedJob;
        if (length < MinJob || length > MaxJob)
        {
            throw ScheduleErrors.DurationOutsideHours();
        }

        string? strict = null;
        if (request.SpecialtyId is { } specialtyId)
        {
            strict = await db.Specialties.AsNoTracking().Where(s => s.Id == specialtyId).Select(s => s.Name)
                .SingleOrDefaultAsync(cancellationToken) ?? throw ScheduleErrors.SpecialtyNotFound();
        }

        var technicians = await TechniciansAsync(request.TechnicianId, cancellationToken);
        if (request.TechnicianId is not null && technicians.Count == 0)
        {
            throw ScheduleErrors.TechnicianNotFound();
        }

        if (strict is not null)
        {
            technicians = technicians.Where(t => t.Specialties.Any(s => s.SpecialtyId == request.SpecialtyId)).ToList();
        }

        // The trade the ranking uses: the chosen specialty, else the first specialty whose words fit the case.
        var trade = strict;
        if (trade is null && work.Count > 0)
        {
            var names = await db.Specialties.AsNoTracking().Where(s => s.ArchivedAt == null)
                .OrderBy(s => s.Name).Select(s => s.Name).ToListAsync(cancellationToken);
            trade = names.FirstOrDefault(n => TechnicianOptions.Fits([n], work));
        }

        var now = clock.GetUtcNow();
        var notBefore = request.From is { } asked && asked > now ? asked : now;
        var firstDay = LocalDay(notBefore);
        var placed = (await JobsAsync(technicians.Select(t => t.Id).ToList(), request.CaseId, cancellationToken))
            .Select(Place)
            .OfType<Placed>()
            .ToList();

        var wanted = request.TechnicianId is null ? 1 : MaxSuggestions;
        var found = new List<(Technician Who, bool Fits, string? Match, DateTimeOffset Start, decimal WeekHours)>();
        foreach (var t in technicians)
        {
            var mine = placed.Where(p => p.Job.TechnicianId == t.Id).ToList();
            var busy = mine.Where(p => p.Timed).Select(p => (p.Start, p.End)).ToList();
            var match = strict ?? t.Specialties.Select(s => s.Specialty.Name).Order(StringComparer.CurrentCulture).FirstOrDefault(n => TechnicianOptions.Fits([n], work));
            var slots = 0;
            for (var day = firstDay; day < firstDay.AddDays(SearchDays) && slots < wanted; day = day.AddDays(1))
            {
                if (FirstFree(day, notBefore, length, busy) is not { } start)
                {
                    continue;
                }

                var week = WeekStart(day);
                var weekHours = HoursWithin(mine, At(week, TimeOnly.MinValue), At(week.AddDays(7), TimeOnly.MinValue));
                found.Add((t, match is not null, match, start, weekHours));
                slots++;
            }
        }

        var prefer = trade is not null;
        var suggestions = found
            .OrderByDescending(f => prefer && f.Fits)
            .ThenBy(f => f.Start)
            .ThenBy(f => f.WeekHours)
            .ThenBy(f => f.Who.FullName, StringComparer.CurrentCulture)
            .Take(MaxSuggestions)
            .Select(f => new SlotSuggestionResponse(
                f.Who.Id, f.Who.FullName, f.Start.ToUniversalTime(), (f.Start + length).ToUniversalTime(), f.Fits, f.WeekHours,
                Reason(prefer, f.Match, f.Start, f.WeekHours, now)))
            .ToList();
        return new SlotSuggestionsResponse(Math.Round((decimal)length.TotalHours, 1), trade, suggestions);
    }

    /// <summary>A short line, no sentence: "Electrical · Free tomorrow 08:00 · 3 h this week".</summary>
    internal static string Reason(bool prefer, string? match, DateTimeOffset start, decimal weekHours, DateTimeOffset now)
    {
        var parts = new List<string>();
        if (prefer)
        {
            parts.Add(match ?? "Other trade");
        }

        parts.Add($"Free {When(start, now)}");
        parts.Add(weekHours == 0 ? "Free week" : string.Create(CultureInfo.InvariantCulture, $"{weekHours:0.#} h this week"));
        return string.Join(" · ", parts);
    }

    /// <summary>"today 14:00", "tomorrow 08:00" or "Mon 28/12 08:00", in Vietnam time.</summary>
    internal static string When(DateTimeOffset at, DateTimeOffset now)
    {
        var local = at.ToOffset(Vietnam);
        var days = LocalDay(at).DayNumber - LocalDay(now).DayNumber;
        var time = local.ToString("HH:mm", CultureInfo.InvariantCulture);
        return days switch
        {
            0 => $"today {time}",
            1 => $"tomorrow {time}",
            _ => local.ToString("ddd dd/MM HH:mm", CultureInfo.InvariantCulture),
        };
    }

    /// <summary>Active technicians (or the one asked for) with their specialties, by name.</summary>
    private async Task<List<Technician>> TechniciansAsync(long? only, CancellationToken cancellationToken) =>
        await db.Technicians.AsNoTracking()
            .Include(t => t.Specialties).ThenInclude(s => s.Specialty)
            .Where(t => t.Status == UserStatus.Active && (only == null || t.Id == only))
            .OrderBy(t => t.FullName)
            .ToListAsync(cancellationToken);

    /// <summary>The buildings the caller looks after (a technician has none: he only sees his own jobs).</summary>
    private async Task<HashSet<long>> MyBuildingsAsync(CancellationToken cancellationToken)
    {
        var userId = currentUser.Id;
        var ids = currentUser.Role switch
        {
            UserRole.Staff => await db.StaffBuildingAssignments.Where(a => a.StaffId == userId)
                .Select(a => a.BuildingId).ToListAsync(cancellationToken),
            UserRole.Manager => await db.ManagerBuildingAssignments.Where(a => a.ManagerId == userId)
                .Select(a => a.BuildingId).ToListAsync(cancellationToken),
            _ => [],
        };
        return ids.ToHashSet();
    }

    /// <summary>The jobs the technicians still have to do, without <paramref name="except"/> (the case being planned).</summary>
    private async Task<List<Job>> JobsAsync(List<long> technicianIds, long? except, CancellationToken cancellationToken) =>
        await db.Cases.AsNoTracking()
            .Where(c => c.AssignedTechnicianId != null && technicianIds.Contains(c.AssignedTechnicianId.Value)
                        && OpenStatuses.Contains(c.Status) && c.Id != except)
            .Select(c => new Job(
                c.Id,
                c.AssignedTechnicianId!.Value,
                c.Title,
                c.Status,
                c.TriggerWorkOrderId != null,
                c.PlannedStartAt,
                c.PlannedEndAt,
                c.StartedAt,
                c.EmergencyAt,
                c.AcknowledgedAt,
                c.DueAt,
                c.SubmittedAt,
                c.TriggerWorkOrder == null ? null : c.TriggerWorkOrder.EstimatedHours,
                c.Room.Floor.BuildingId))
            .ToListAsync(cancellationToken);
}
