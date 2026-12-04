namespace SmartMaint.Api.Modules.Notifications.Dtos;

/// <summary>CaseId = the case it is about; empty for other messages and on old ones (their text may carry the code).</summary>
public sealed record NotificationResponse(long Id, string Details, DateTimeOffset SentAt, long? CaseId);
