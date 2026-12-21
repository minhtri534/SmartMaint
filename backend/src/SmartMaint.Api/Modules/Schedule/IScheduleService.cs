using SmartMaint.Api.Modules.Schedule.Dtos;

namespace SmartMaint.Api.Modules.Schedule;

/// <summary>
/// Council 21/12 (comment 7): the technicians' calendar and suggested times. Read only: busy time comes from the cases
/// a technician still has to do (planned window, emergencies, preventive work orders); nothing is stored.
/// </summary>
public interface IScheduleService
{
    /// <summary>
    /// Staff and managers: every active technician (titles only for cases of their buildings). A technician: his own
    /// week only.
    /// </summary>
    Task<ScheduleResponse> GetAsync(ScheduleQuery query, CancellationToken cancellationToken);

    /// <summary>
    /// Staff and managers: the best three technicians for a job with their first free slot, or one technician's next
    /// free slots. Only a suggestion: nothing changes.
    /// </summary>
    Task<SlotSuggestionsResponse> SuggestAsync(SlotSuggestionRequest request, CancellationToken cancellationToken);
}
