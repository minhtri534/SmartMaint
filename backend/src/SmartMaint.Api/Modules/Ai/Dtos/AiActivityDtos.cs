using SmartMaint.Api.Common.Models;
using SmartMaint.Api.Entities.Accounts;

namespace SmartMaint.Api.Modules.Ai.Dtos;

/// <summary>Which AI feature was used (AiConversation.ContextType).</summary>
public enum AiFeature
{
    /// <summary>The assistant chat (every role but the Administrator).</summary>
    Chat,

    /// <summary>The category / urgency suggestion while a customer writes a request.</summary>
    CaseRequest,

    /// <summary>The staff's "who should take this case" suggestion.</summary>
    TechnicianSuggestion,
}

/// <summary>
/// ADM: filters of the AI activity screen, e.g. <c>?role=customer&amp;feature=chat&amp;answered=false&amp;from=2026-11-01</c>.
/// </summary>
public sealed record AiActivityQuery : PageRequest
{
    public UserRole? Role { get; init; }
    public AiFeature? Feature { get; init; }

    /// <summary>true = the AI answered; false = no answer (AI off, busy, timed out).</summary>
    public bool? Answered { get; init; }

    /// <summary>First day included (UTC date).</summary>
    public DateOnly? From { get; init; }

    /// <summary>Last day included (UTC date).</summary>
    public DateOnly? To { get; init; }
}

/// <summary>
/// One question asked to the AI — its metadata only (Leader 29/09, BR-16: who asked, when, role, status).
/// The question and the answer are deliberately NOT part of this record.
/// </summary>
public sealed record AiActivityResponse(
    long Id,
    DateTimeOffset SentAt,
    long UserId,
    string UserName,
    UserRole Role,
    AiFeature Feature,
    bool Answered);

/// <summary>Counts for the same filters (the line under the title and the small figures).</summary>
public sealed record AiActivitySummaryResponse(
    int Total,
    int Answered,
    int Unanswered,
    int People,
    IReadOnlyDictionary<UserRole, int> ByRole,
    IReadOnlyDictionary<AiFeature, int> ByFeature);
