using FluentValidation;
using SmartMaint.Api.Common.Models;
using SmartMaint.Api.Modules.Assets.Dtos;

namespace SmartMaint.Api.Modules.Assets.Validators;

// Same rules as the web form (frontend/src/features/assets/schemas.ts).

public sealed class AssetRequestValidator : AbstractValidator<AssetRequest>
{
    public AssetRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().Must(n => n.Trim().Length >= 2).WithMessage("At least 2 characters.")
            .MaximumLength(150);
        RuleFor(x => x.RoomId).GreaterThan(0).WithMessage("Choose the room of the asset.");
        RuleFor(x => x.TypeId).GreaterThan(0).WithMessage("Choose the asset type.");
        RuleFor(x => x.ManufacturerId).GreaterThan(0).When(x => x.ManufacturerId is not null);
        RuleFor(x => x.WarrantyEndDate).Must(AssetRules.ValidWarranty).When(x => x.WarrantyEndDate is not null)
            .WithMessage(AssetRules.WarrantyMessage);
        RuleFor(x => x.Quantity).InclusiveBetween(1, AssetRules.MaxQuantity).WithMessage(AssetRules.QuantityMessage);
        RuleFor(x => x.SerialNumber).MaximumLength(100);
        RuleFor(x => x.Model).MaximumLength(100);
        RuleFor(x => x.ProductionDate).Must(AssetRules.ValidProductionDate).WithMessage(AssetRules.ProductionMessage);
        RuleFor(x => x.InstallDate).Must(AssetRules.ValidInstallDate).WithMessage(AssetRules.InstallMessage);
        RuleFor(x => x).Must(x => AssetRules.InstalledAfterMade(x.ProductionDate, x.InstallDate))
            .WithName(nameof(AssetRequest.InstallDate)).WithMessage(AssetRules.InstallBeforeMadeMessage);
        RuleFor(x => x.Specs).Must(AssetRules.ValidSpecs).WithMessage(AssetRules.SpecsMessage);
    }
}

public sealed class AssetListQueryValidator : AbstractValidator<AssetListQuery>
{
    public AssetListQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, PageRequest.MaxPageSize);
        RuleFor(x => x.Search).MaximumLength(100);
    }
}

/// <summary>Council 21/12: dates, numbers and specs in a believable range.</summary>
public static class AssetRules
{
    public const int MaxQuantity = 100_000;
    public const int MaxSpecs = 20;
    public const string QuantityMessage = "The quantity must be between 1 and 100,000.";
    public const string ProductionMessage = "The production date must be between 1950 and today.";
    public const string InstallMessage = "The install date must be between 1990 and today.";
    public const string InstallBeforeMadeMessage = "The asset cannot be installed before its production date.";
    public const string SpecsMessage = "At most 20 spec rows; each needs a name (up to 50 characters) and a value (up to 200).";

    public static bool ValidProductionDate(DateOnly? v) => ValidProductionDateAt(v, DateTimeOffset.UtcNow);

    public static bool ValidProductionDateAt(DateOnly? v, DateTimeOffset now) =>
        v is not { } d || (d >= MinProduction && d <= VietnamToday(now));

    public static bool ValidInstallDate(DateOnly? v) => ValidInstallDateAt(v, DateTimeOffset.UtcNow);

    public static bool ValidInstallDateAt(DateOnly? v, DateTimeOffset now) =>
        v is not { } d || (d >= MinWarranty && d <= VietnamToday(now));

    /// <summary>The app works in Vietnam time (UTC+7): "today" and "this year" are taken there, not in UTC.</summary>
    public static DateOnly VietnamToday(DateTimeOffset now) =>
        DateOnly.FromDateTime(now.ToOffset(Schedule.ScheduleRules.Vietnam).DateTime);

    public static bool InstalledAfterMade(DateOnly? productionDate, DateOnly? installDate) =>
        productionDate is not { } made || installDate is not { } d || d >= made;

    public static bool ValidSpecs(IReadOnlyList<Dtos.AssetSpecDto>? specs) =>
        specs is null || (specs.Count <= MaxSpecs && specs.All(s =>
            !string.IsNullOrWhiteSpace(s.Name) && s.Name.Trim().Length <= 50 && (s.Value ?? "").Trim().Length <= 200
            && !string.IsNullOrWhiteSpace(s.Value)));

    public static readonly DateOnly MinProduction = new(1950, 1, 1);
    public static readonly DateOnly MinWarranty = new(1990, 1, 1);
    public static readonly DateOnly MaxWarranty = new(2099, 12, 31);
    public const string WarrantyMessage = "The warranty end date must be between 1990 and 2099.";

    public static bool ValidWarranty(DateOnly? date) => date is not { } d || (d >= MinWarranty && d <= MaxWarranty);
}
