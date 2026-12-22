using SmartMaint.Api.Common.Errors;

namespace SmartMaint.Api.Modules.Assets;

/// <summary>Every error the Assets module can return. Codes are part of the API contract.</summary>
internal static class AssetErrors
{
    // Also returned for an asset outside the caller's buildings (B3).
    public static AppException NotFound() =>
        new(ErrorKind.NotFound, "asset.not_found", "Asset not found.");

    public static AppException UnknownRoom() =>
        new(ErrorKind.BadRequest, "asset.unknown_room", "Choose the room of the asset.");

    public static AppException UnknownType() =>
        new(ErrorKind.BadRequest, "asset.unknown_type", "Choose the asset type.");

    public static AppException UnknownManufacturer() =>
        new(ErrorKind.BadRequest, "asset.unknown_manufacturer", "This manufacturer does not exist.");

    public static AppException NameTaken() =>
        new(ErrorKind.Conflict, "asset.name_taken", "This room already has an asset with this name.");

    public static AppException OpenCases(int count) =>
        new(ErrorKind.Conflict, "asset.open_cases", $"This asset still has {count} open case(s): it cannot be retired yet.");

    public static AppException OpenCaseChange() =>
        new(ErrorKind.Conflict, "asset.open_case_change",
            "This asset has an open case: finish it before changing the room or the type, or making the lot smaller.");

    public static AppException LastInPlan(string plan) =>
        new(ErrorKind.Conflict, "asset.last_in_plan",
            $"This is the only asset of the maintenance plan \"{plan}\": archive the plan before moving the asset to another building.");

    public static AppException TypeInPlan() =>
        new(ErrorKind.Conflict, "asset.type_in_plan",
            "A maintenance plan services this asset as its current type: take it out of the plan before changing the type.");

    public static AppException InPlan() =>
        new(ErrorKind.Conflict, "asset.in_plan", "This asset is in a maintenance plan: retire it instead of deleting it.");

    public static AppException HasHistory() =>
        new(ErrorKind.Conflict, "asset.has_history", "This asset has a repair history: retire it instead of deleting it.");

    public static AppException ActionNotAllowed() =>
        new(ErrorKind.Conflict, "asset.action_not_allowed", "This action is not possible for this asset any more. Reload the page.");

    public static AppException ItemQuantity() =>
        new(ErrorKind.BadRequest, "asset.item_quantity",
            "Assets of this type are tracked one by one: the quantity is 1. Use a type tracked as a lot for many alike things.");

    public static AppException UnknownPhoto() =>
        new(ErrorKind.BadRequest, "asset.unknown_photo", "The photo must be a JPEG, PNG or WebP image.");

    public static AppException BulkInPlan() =>
        new(ErrorKind.BadRequest, "asset.bulk_in_plan",
            "A lot (an asset counted by quantity) cannot be in a maintenance plan: only assets tracked one by one can.");
}
