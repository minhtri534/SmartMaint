using SmartMaint.Api.Common.Errors;

namespace SmartMaint.Api.Modules.Schedule;

internal static class ScheduleErrors
{
    public static AppException InvalidRange() =>
        new(ErrorKind.BadRequest, "schedule.invalid_range",
            $"Choose an end day on or after the start day, at most {ScheduleRules.MaxRangeDays} days in all.");

    public static AppException OwnScheduleOnly() =>
        new(ErrorKind.Forbidden, "schedule.own_only", "A technician sees only his own schedule.");

    public static AppException TechnicianNotFound() =>
        new(ErrorKind.NotFound, "schedule.technician_not_found", "This technician was not found or is not active.");

    public static AppException PlaceRequired() =>
        new(ErrorKind.BadRequest, "schedule.place_required", "Choose a case or a building.");

    public static AppException CaseNotFound() =>
        new(ErrorKind.NotFound, "schedule.case_not_found", "This case was not found in your buildings.");

    public static AppException BuildingNotFound() =>
        new(ErrorKind.NotFound, "schedule.building_not_found", "This building was not found in your buildings.");

    public static AppException SpecialtyNotFound() =>
        new(ErrorKind.NotFound, "schedule.specialty_not_found", "This specialty was not found.");

    public static AppException DurationOutsideHours() =>
        new(ErrorKind.BadRequest, "schedule.duration_outside_hours",
            "A job must fit in one working day: between 30 minutes and 9 hours (08:00-17:00).");
}
