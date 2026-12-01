using Microsoft.AspNetCore.Mvc;
using SmartMaint.Api.Common.Models;
using SmartMaint.Api.Common.Security;
using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Modules.Ai;
using SmartMaint.Api.Modules.Ai.Dtos;

namespace SmartMaint.Api.Controllers;

/// <summary>
/// The Administrator's AI activity screen (Leader 29/09): metadata of every question asked to the AI — who, when,
/// role, feature, answered or not. The content stays private: no endpoint returns it to the Administrator.
/// </summary>
[ApiController]
[Route("api/ai-activity")]
[Produces("application/json")]
[AuthorizeRoles(UserRole.Admin)]
public sealed class AiActivityController(IAiActivityService activity) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<AiActivityResponse>> List([FromQuery] AiActivityQuery query, CancellationToken cancellationToken) =>
        activity.ListAsync(query, cancellationToken);

    [HttpGet("summary")]
    public Task<AiActivitySummaryResponse> Summary([FromQuery] AiActivityQuery query, CancellationToken cancellationToken) =>
        activity.SummaryAsync(query, cancellationToken);
}
