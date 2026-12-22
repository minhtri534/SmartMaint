using SmartMaint.Api.Common.Errors;

namespace SmartMaint.Api.Modules.CatalogAdmin;

/// <summary>Every error the CatalogAdmin module can return. Codes are part of the API contract.</summary>
internal static class CatalogAdminErrors
{
    public static AppException NotFound() =>
        new(ErrorKind.NotFound, "catalog.not_found", "This item does not exist.");

    public static AppException Duplicate() =>
        new(ErrorKind.Conflict, "catalog.duplicate", "An item with this code or name already exists.");

    public static AppException InUse(int count) =>
        new(ErrorKind.Conflict, "catalog.in_use", $"{count} record(s) still use this item: it cannot be deleted.");

    public static AppException SystemItem() =>
        new(ErrorKind.Conflict, "catalog.system_item",
            "\"Preventive maintenance\" belongs to the maintenance plans: it cannot be changed or used here.");

    public static AppException UnknownAssetType() =>
        new(ErrorKind.BadRequest, "catalog.unknown_asset_type", "Choose an asset type from the list.");

    public static AppException UnknownCategory() =>
        new(ErrorKind.BadRequest, "catalog.unknown_category", "Choose an asset category.");

    public static AppException TrackingHasLots() =>
        new(ErrorKind.Conflict, "catalog.tracking_has_lots",
            "Some assets of this type are lots with a quantity above 1: split or change them before tracking the type one by one.");

    public static AppException TrackingInPlan() =>
        new(ErrorKind.Conflict, "catalog.tracking_in_plan",
            "Assets of this type are in a maintenance plan: a type tracked as lots cannot be planned. Take them out of the plan first.");
}
