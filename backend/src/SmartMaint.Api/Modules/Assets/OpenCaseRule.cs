using SmartMaint.Api.Common.Errors;
using SmartMaint.Api.Entities.Buildings;

namespace SmartMaint.Api.Modules.Assets;

/// <summary>
/// Audit 22/12: an open case sends a technician to the asset's room, names a fault of its type and counts the broken
/// ones of a lot. Until it is finished the asset keeps its room and type, and a lot does not get smaller. One rule for
/// the check of a setup request and for the change itself.
/// </summary>
internal static class OpenCaseRule
{
    /// <param name="roomId">The room it would go to; null = a room the same request adds.</param>
    public static AppException? Check(bool hasOpenCase, Asset now, long? roomId, long typeId, int quantity) =>
        hasOpenCase && (roomId != now.RoomId || typeId != now.TypeId || quantity < now.Quantity)
            ? AssetErrors.OpenCaseChange()
            : null;
}
