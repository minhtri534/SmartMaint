using Microsoft.EntityFrameworkCore;
using SmartMaint.Api.Common.Models;
using SmartMaint.Api.Data;
using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Core;
using SmartMaint.Api.Modules.Ai.Dtos;

namespace SmartMaint.Api.Modules.Ai;

internal sealed class AiActivityService(AppDbContext db) : IAiActivityService
{
    /// <summary>ContextType text ↔ feature (the values AiService writes).</summary>
    private static readonly Dictionary<AiFeature, string> ContextOf = new()
    {
        [AiFeature.Chat] = AiService.ChatContext,
        [AiFeature.CaseRequest] = AiService.RequestContext,
        [AiFeature.TechnicianSuggestion] = AiService.TechnicianContext,
    };

    private static AiFeature FeatureOf(string contextType) =>
        ContextOf.FirstOrDefault(p => p.Value == contextType) is { Value: not null } match ? match.Key : AiFeature.Chat;

    public async Task<PagedResult<AiActivityResponse>> ListAsync(AiActivityQuery query, CancellationToken cancellationToken)
    {
        var rows = Filter(query);
        var total = await rows.CountAsync(cancellationToken);
        // The projection names every column read: Message and Reply are never selected, only whether a reply exists.
        var page = await rows
            .OrderByDescending(m => m.SentAt).ThenByDescending(m => m.Id)
            .Skip(query.Skip).Take(query.PageSize)
            .Select(m => new
            {
                m.Id,
                m.SentAt,
                m.Conversation.UserId,
                m.Conversation.User.FullName,
                m.Conversation.User.Role,
                m.Conversation.ContextType,
                Answered = m.Reply != null,
            })
            .ToListAsync(cancellationToken);

        var items = page
            .Select(m => new AiActivityResponse(m.Id, m.SentAt, m.UserId, m.FullName, m.Role, FeatureOf(m.ContextType), m.Answered))
            .ToList();
        return new PagedResult<AiActivityResponse>(items, query.Page, query.PageSize, total);
    }

    public async Task<AiActivitySummaryResponse> SummaryAsync(AiActivityQuery query, CancellationToken cancellationToken)
    {
        var rows = await Filter(query)
            .Select(m => new { m.Conversation.UserId, m.Conversation.User.Role, m.Conversation.ContextType, Answered = m.Reply != null })
            .ToListAsync(cancellationToken);

        var answered = rows.Count(r => r.Answered);
        return new AiActivitySummaryResponse(
            rows.Count,
            answered,
            rows.Count - answered,
            rows.Select(r => r.UserId).Distinct().Count(),
            rows.GroupBy(r => r.Role).ToDictionary(g => g.Key, g => g.Count()),
            rows.GroupBy(r => FeatureOf(r.ContextType)).ToDictionary(g => g.Key, g => g.Count()));
    }

    private IQueryable<AiMessage> Filter(AiActivityQuery query)
    {
        var rows = db.AiMessages.AsNoTracking();
        if (query.Role is { } role)
        {
            rows = rows.Where(m => m.Conversation.User.Role == role);
        }

        if (query.Feature is { } feature)
        {
            var context = ContextOf[feature];
            rows = rows.Where(m => m.Conversation.ContextType == context);
        }

        if (query.Answered is { } answered)
        {
            rows = answered ? rows.Where(m => m.Reply != null) : rows.Where(m => m.Reply == null);
        }

        if (query.From is { } from)
        {
            var start = new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            rows = rows.Where(m => m.SentAt >= start);
        }

        if (query.To is { } to)
        {
            var end = new DateTimeOffset(to.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            rows = rows.Where(m => m.SentAt < end);
        }

        return rows;
    }
}
