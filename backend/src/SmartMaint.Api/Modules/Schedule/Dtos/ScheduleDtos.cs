using SmartMaint.Api.Entities.Cases;

namespace SmartMaint.Api.Modules.Schedule.Dtos;

/// <summary>The technicians' week (council 21/12, comment 7): local days From..To (Vietnam time), both included.</summary>
public sealed record ScheduleQuery
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }

    /// <summary>Only this technician. A technician always gets his own week.</summary>
    public long? TechnicianId { get; init; }
}

/// <summary>What a block of the calendar is: a repair (F3), a preventive work order (F2) or an emergency (F4).</summary>
public enum ScheduleBlockKind
{
    Repair,
    Preventive,
    Emergency,
}

/// <summary>
/// One job a technician still has to do, placed on the calendar. Timed = false: a preventive work order without a
/// planned time, shown on its due day (Start = 08:00 that day, End = Start + its estimated hours). Title is empty for a
/// case outside the caller's buildings (the caller only sees that the technician is busy then).
/// </summary>
public sealed record ScheduleBlockResponse(
    long CaseId,
    string Code,
    string? Title,
    ScheduleBlockKind Kind,
    CaseStatus Status,
    DateTimeOffset Start,
    DateTimeOffset End,
    bool Timed,
    bool Mine);

/// <summary>One row of the calendar. BookedHours = the hours of the blocks inside the range.</summary>
public sealed record TechnicianScheduleResponse(
    long Id,
    string FullName,
    IReadOnlyList<string> Specialties,
    decimal BookedHours,
    IReadOnlyList<ScheduleBlockResponse> Blocks);

public sealed record ScheduleResponse(DateOnly From, DateOnly To, IReadOnlyList<TechnicianScheduleResponse> Technicians);

/// <summary>
/// Who could do this job, and when. Give a case (its building and trade come from it) or a building, optionally a
/// specialty (only technicians who have it), the length in hours (default: the case's planned length, else 2 h), one
/// technician (his next free slots instead of the best three technicians), and the earliest start (default: now).
/// </summary>
public sealed record SlotSuggestionRequest(
    long? CaseId = null,
    long? BuildingId = null,
    long? SpecialtyId = null,
    decimal? DurationHours = null,
    long? TechnicianId = null,
    DateTimeOffset? From = null);

/// <summary>
/// One suggested slot. Fits = the technician's specialty fits the job. WeekHours = hours already booked in the week of
/// the slot. Reason = a short template line; the web may swap in the AI's sentence for the first one.
/// </summary>
public sealed record SlotSuggestionResponse(
    long TechnicianId,
    string FullName,
    DateTimeOffset Start,
    DateTimeOffset End,
    bool Fits,
    decimal WeekHours,
    string Reason);

/// <summary>At most three suggestions, best first. Specialty = the trade the ranking used (null when unknown).</summary>
public sealed record SlotSuggestionsResponse(
    decimal DurationHours,
    string? Specialty,
    IReadOnlyList<SlotSuggestionResponse> Suggestions);
