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

/// <summary>Council 21/12: a warranty end date in a believable range.</summary>
internal static class AssetRules
{
    public static readonly DateOnly MinWarranty = new(1990, 1, 1);
    public static readonly DateOnly MaxWarranty = new(2099, 12, 31);
    public const string WarrantyMessage = "The warranty end date must be between 1990 and 2099.";

    public static bool ValidWarranty(DateOnly? date) => date is not { } d || (d >= MinWarranty && d <= MaxWarranty);
}
