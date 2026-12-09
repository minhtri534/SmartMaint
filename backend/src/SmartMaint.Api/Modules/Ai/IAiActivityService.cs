using SmartMaint.Api.Common.Models;
using SmartMaint.Api.Modules.Ai.Dtos;

namespace SmartMaint.Api.Modules.Ai;

/// <summary>
/// The Administrator's view of AI use (Leader 29/09, team rules): who asked, when, with which role and feature, and
/// whether the AI answered. Never the content of a question or an answer.
/// </summary>
public interface IAiActivityService
{
    /// <summary>The questions, newest first.</summary>
    Task<PagedResult<AiActivityResponse>> ListAsync(AiActivityQuery query, CancellationToken cancellationToken);

    /// <summary>Counts for the same filters (paging ignored).</summary>
    Task<AiActivitySummaryResponse> SummaryAsync(AiActivityQuery query, CancellationToken cancellationToken);
}
