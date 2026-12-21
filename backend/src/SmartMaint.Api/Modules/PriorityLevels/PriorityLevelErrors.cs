using SmartMaint.Api.Common.Errors;

namespace SmartMaint.Api.Modules.PriorityLevels;

internal static class PriorityLevelErrors
{
    public static AppException NotFound() =>
        new(ErrorKind.NotFound, "priority_level.not_found", "Urgency level not found.");

    public static AppException OutOfOrder(string detail) =>
        new(ErrorKind.Conflict, "priority_level.out_of_order", $"A more urgent level cannot have more time. {detail}");
}
