using SmartMaint.Api.Common.Errors;

namespace SmartMaint.Api.Modules.Accounts;

/// <summary>Every error the Accounts module can return. Codes are part of the API contract.</summary>
internal static class AccountErrors
{
    public static AppException NotFound() =>
        new(ErrorKind.NotFound, "account.not_found", "Account not found.");

    public static AppException UsernameTaken() =>
        new(ErrorKind.Conflict, "account.username_taken", "This username is already used.");

    public static AppException PhoneTaken() =>
        new(ErrorKind.Conflict, "account.phone_taken", "Another account already has this phone number.");

    public static AppException EmailTaken() =>
        new(ErrorKind.Conflict, "account.email_taken", "This e-mail is already used by another account.");

    public static AppException UnknownSpecialty() =>
        new(ErrorKind.BadRequest, "account.unknown_specialty", "One of the specialties does not exist.");

    public static AppException UnknownBuilding() =>
        new(ErrorKind.BadRequest, "account.unknown_building", "One of the buildings does not exist.");

    public static AppException ActionNotAllowed() =>
        new(ErrorKind.Conflict, "account.action_not_allowed",
            "This action is not possible for this account any more. Reload the page.");

    public static AppException OpenWork(int count) =>
        new(ErrorKind.Conflict, "account.open_work",
            $"This technician still holds {count} open case(s). Reassign them first.");

    public static AppException PrimaryLeaves(string building) =>
        new(ErrorKind.Conflict, "account.primary_leaves",
            $"This staff member is the primary of {building}. Choose another primary staff member for {building} first.");

    public static AppException BackupNeedsPrimary(string building) =>
        new(ErrorKind.Conflict, "account.backup_needs_primary",
            $"{building} has no primary staff member yet. Choose its primary first, then the backup.");

    public static AppException PrimaryElsewhere(string held, string wanted) =>
        new(ErrorKind.Conflict, "account.primary_elsewhere",
            $"This staff member is already the primary of {held}. One staff member is the primary of one building only: choose another primary for {wanted}.");

    public static AppException LastManager(string building) =>
        new(ErrorKind.Conflict, "account.last_manager",
            $"This is the only active manager of {building}. Assign another manager to {building} first.");

    public static AppException NotActive() =>
        new(ErrorKind.Conflict, "account.not_active",
            "This account is deactivated. Reactivate it first, then choose its buildings.");

    public static AppException InPlan(string plan) =>
        new(ErrorKind.Conflict, "account.in_plan",
            $"This technician is named on the maintenance plan \"{plan}\". Change the technician on that plan first.");

    public static AppException LastAdmin() =>
        new(ErrorKind.Conflict, "account.last_admin", "The system must keep at least one active Administrator.");
}
