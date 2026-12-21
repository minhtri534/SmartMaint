using Microsoft.AspNetCore.Mvc;
using SmartMaint.Api.Common.Security;
using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Modules.Schedule;
using SmartMaint.Api.Modules.Schedule.Dtos;

namespace SmartMaint.Api.Controllers;

/// <summary>
/// Council 21/12 (comment 7): the technicians' calendar and suggested times. Read only: nothing here changes a case;
/// the staff member still chooses on the work order form, where the double-booking check runs.
/// </summary>
[ApiController]
[Route("api/schedule")]
[Produces("application/json")]
[AuthorizeRoles(UserRole.Staff, UserRole.Manager, UserRole.Technician)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
public sealed class ScheduleController(IScheduleService schedule) : ControllerBase
{
    /// <summary>The week (or any range up to 6 weeks): one row per technician; a technician gets his own row only.</summary>
    [HttpGet]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<ScheduleResponse> Get([FromQuery] ScheduleQuery query, CancellationToken cancellationToken) =>
        schedule.GetAsync(query, cancellationToken);

    /// <summary>Who could do this job and when: the best three, or one technician's next free slots.</summary>
    [HttpPost("suggestions")]
    [AuthorizeRoles(UserRole.Staff, UserRole.Manager)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<SlotSuggestionsResponse> Suggestions(SlotSuggestionRequest request, CancellationToken cancellationToken) =>
        schedule.SuggestAsync(request, cancellationToken);
}
