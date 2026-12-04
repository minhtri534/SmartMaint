using SmartMaint.Api.Common.Errors;

namespace SmartMaint.Api.Modules.Auth;

/// <summary>Every error the Auth module can return. Codes are part of the API contract.</summary>
internal static class AuthErrors
{
    // Never say which of username / password was wrong (AUTH-01).
    public static AppException InvalidCredentials() =>
        new(ErrorKind.Unauthorized, "auth.invalid_credentials", "E-mail or password is incorrect.");

    /// <summary>
    /// BM02 defect CM-05: the wait in minutes, not a clock time in UTC (the people signing in read Vietnam time and the
    /// server cannot know the phone's or browser's zone).
    /// </summary>
    public static AppException AccountLocked(DateTimeOffset until, DateTimeOffset now)
    {
        var minutes = Math.Max(1, (int)Math.Ceiling((until - now).TotalMinutes));
        return new(ErrorKind.Forbidden, "auth.account_locked",
            $"Too many failed attempts. Try again in {minutes} minute{(minutes == 1 ? string.Empty : "s")}.");
    }

    public static AppException AccountDeactivated() =>
        new(ErrorKind.Forbidden, "auth.account_deactivated",
            "This account has been deactivated. Please contact the Administrator.");

    public static AppException WrongCurrentPassword() =>
        new(ErrorKind.BadRequest, "auth.wrong_current_password", "Current password is incorrect.");

    public static AppException UserNotFound() =>
        new(ErrorKind.NotFound, "auth.user_not_found", "User not found.");
}
