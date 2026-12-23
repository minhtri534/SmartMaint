using FluentValidation;
using SmartMaint.Api.Modules.Facilities.Dtos;

namespace SmartMaint.Api.Modules.Facilities.Validators;

// Same rules as the web dialogs (frontend/src/features/facilities/schemas.ts).

public sealed class BuildingRequestValidator : AbstractValidator<BuildingRequest>
{
    public BuildingRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().Must(n => n.Trim().Length >= 2).WithMessage("At least 2 characters.")
            .MaximumLength(100);
        RuleFor(x => x.Address).MaximumLength(200);
        RuleFor(x => x.AreaM2).Must(FacilityRules.ValidArea).WithMessage(FacilityRules.AreaMessage);
        RuleFor(x => x.BasementFloors).Must(FacilityRules.ValidBasements).WithMessage(FacilityRules.BasementMessage);
        RuleFor(x => x.StairCount).Must(FacilityRules.ValidStairs).WithMessage(FacilityRules.StairMessage);
        RuleFor(x => x.YearInUse).Must(FacilityRules.ValidYearInUse).WithMessage(FacilityRules.YearInUseMessage);
    }
}

/// <summary>Council 21/12: building specs in a believable range. Same numbers as the CHECKs on the buildings table.</summary>
public static class FacilityRules
{
    public const string AreaMessage = "The area must be between 1 and 1,000,000 m².";
    public const string BasementMessage = "Basement floors: 0 to 10.";
    public const string StairMessage = "Stairs: 0 to 50.";
    public const string YearInUseMessage = "The year in use must be between 1900 and this year.";

    public static bool ValidArea(decimal? v) => v is not { } a || (a >= 1 && a <= 1_000_000);
    public static bool ValidBasements(int? v) => v is not { } n || n is >= 0 and <= 10;
    public static bool ValidStairs(int? v) => v is not { } n || n is >= 0 and <= 50;
    public static bool ValidYearInUse(int? v) => ValidYearInUseAt(v, DateTimeOffset.UtcNow);

    /// <summary>"This year" in Vietnam time, like the asset rules.</summary>
    public static bool ValidYearInUseAt(int? v, DateTimeOffset now) =>
        v is not { } y || (y >= 1900 && y <= Assets.Validators.AssetRules.VietnamToday(now).Year);
}

public sealed class FloorRequestValidator : AbstractValidator<FloorRequest>
{
    public FloorRequestValidator()
    {
        RuleFor(x => x.BuildingId).GreaterThan(0);
        RuleFor(x => x.FloorNumber).NotEmpty().MaximumLength(10)
            .Matches("^[A-Za-z0-9]+$").WithMessage("Letters and digits only, e.g. G, B1, 12.");
    }
}

public sealed class RoomRequestValidator : AbstractValidator<RoomRequest>
{
    public RoomRequestValidator()
    {
        RuleFor(x => x.FloorId).GreaterThan(0);
        RuleFor(x => x.RoomNumber).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Kind).IsInEnum();
        RuleFor(x => x.AreaM2).Must(FacilityRules.ValidArea).WithMessage(FacilityRules.AreaMessage);
    }
}
