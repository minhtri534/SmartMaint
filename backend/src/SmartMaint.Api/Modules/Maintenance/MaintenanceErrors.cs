using SmartMaint.Api.Common.Errors;

namespace SmartMaint.Api.Modules.Maintenance;

/// <summary>Every error the Maintenance module (F2) can return. Codes are part of the API contract.</summary>
internal static class MaintenanceErrors
{
    public static AppException ChecklistNotFound() =>
        new(ErrorKind.NotFound, "maintenance.checklist_not_found", "Checklist not found.");

    public static AppException ChecklistNameTaken() =>
        new(ErrorKind.Conflict, "maintenance.checklist_name_taken", "Another checklist already has this name.");

    public static AppException ChecklistInUse(int plans) =>
        new(ErrorKind.Conflict, "maintenance.checklist_in_use", $"{plans} plan(s) use this checklist: it cannot be deleted.");

    public static AppException ChecklistLocked() =>
        new(ErrorKind.Conflict, "maintenance.checklist_locked",
            "A plan that is running or waiting for approval uses this checklist. Save a copy and choose it on the plan.");

    // Also returned for a plan outside the caller's buildings (B3).
    public static AppException PlanNotFound() =>
        new(ErrorKind.NotFound, "maintenance.plan_not_found", "Maintenance plan not found.");

    public static AppException UnknownAsset() =>
        new(ErrorKind.BadRequest, "maintenance.unknown_asset", "One of the assets does not exist or is retired.");

    public static AppException AssetsOfAnotherType() =>
        new(ErrorKind.BadRequest, "maintenance.wrong_asset_type",
            "All assets of a trigger must be of its asset type. Add another trigger for other types.");

    public static AppException AssetsInSeveralBuildings() =>
        new(ErrorKind.BadRequest, "maintenance.several_buildings",
            "All assets of a plan must be in the same building, one of the buildings you look after.");

    public static AppException StartInPast() =>
        new(ErrorKind.BadRequest, "maintenance.start_in_past", "An asset's start date cannot be in the past.");

    public static AppException UnknownTechnician() =>
        new(ErrorKind.BadRequest, "maintenance.unknown_technician", "One of the technicians is not an active technician.");

    public static AppException UnknownTrigger() =>
        new(ErrorKind.BadRequest, "maintenance.unknown_trigger", "One of the triggers is not part of this plan.");

    public static AppException TriggerHasWorkOrders() =>
        new(ErrorKind.Conflict, "maintenance.trigger_has_work_orders",
            "A trigger that already made work orders cannot be removed: end or archive the plan instead.");

    public static AppException LastTrigger() =>
        new(ErrorKind.Conflict, "maintenance.last_trigger", "A plan needs at least one trigger: archive the plan instead.");

    public static AppException TooManyTriggers() =>
        new(ErrorKind.BadRequest, "maintenance.too_many_triggers", $"A plan has at most {MaintenancePlanService.MaxTriggers} triggers.");

    public static AppException TriggerOutsidePlan() =>
        new(ErrorKind.BadRequest, "maintenance.trigger_outside_plan",
            "Every asset's start and end dates must be between the plan's start and end dates.");

    public static AppException AssetInAnotherTrigger() =>
        new(ErrorKind.BadRequest, "maintenance.asset_in_another_trigger",
            "One of the assets is already in another trigger of this plan.");

    public static AppException ActionNotAllowed() =>
        new(ErrorKind.Conflict, "maintenance.action_not_allowed",
            "This action is not possible for this plan any more. Reload the page.");
}
