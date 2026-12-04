using SmartMaint.Api.Common.Models;
using SmartMaint.Api.Entities.Core;
using SmartMaint.Api.Modules.Audit.Dtos;

namespace SmartMaint.Api.Modules.Audit;

/// <summary>
/// The audit trail (ERD: AuditLog, BR-16). Since 01/12 (meeting note, decision 20) the actions of every role are recorded.
/// <see cref="Record(AuditTarget, long, AuditOperation, object?, object?)"/> only adds the row: it is saved by the caller's
/// SaveChanges, together with the change itself, so a change and its audit row are never split.
/// </summary>
public interface IAuditService
{
    /// <summary>An action of the signed-in user, whatever the role, on the record <paramref name="targetId"/>.</summary>
    void Record(AuditTarget target, long targetId, AuditOperation operation, object? oldValue, object? newValue);

    /// <summary>An action of someone who is not the signed-in user yet (sign-in).</summary>
    void Record(long accountId, AuditTarget target, long targetId, AuditOperation operation, object? oldValue, object? newValue);

    /// <summary>ADM-08: newest first, filtered.</summary>
    Task<PagedResult<AuditLogResponse>> ListAsync(AuditLogQuery query, CancellationToken cancellationToken);
}
