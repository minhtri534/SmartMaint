using FluentValidation;
using SmartMaint.Api.Modules.Maintenance.Dtos;

namespace SmartMaint.Api.Modules.Maintenance.Validators;

// Same rules as the web forms (frontend/src/features/maintenance/schemas.ts).

public sealed class ChecklistRequestValidator : AbstractValidator<ChecklistRequest>
{
    public const int MaxItems = 50;

    public ChecklistRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().Must(n => n.Trim().Length >= 3).WithMessage("At least 3 characters.").MaximumLength(120);
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.Tasks).NotEmpty().WithMessage("Add at least one item.")
            .Must(t => t.Count <= MaxItems).WithMessage($"At most {MaxItems} items.");
        RuleForEach(x => x.Tasks).ChildRules(t =>
        {
            t.RuleFor(x => x.Name).NotEmpty().Must(n => n.Trim().Length >= 3).WithMessage("At least 3 characters.").MaximumLength(200);
            t.RuleFor(x => x.Description).MaximumLength(500);
        });
    }
}

/// <summary>
/// The plan itself (decision 21, 01/12). "Not in the past" and "every trigger inside the dates" are checked by the
/// service: an unchanged day of a running plan is fine.
/// </summary>
public sealed class PlanRequestValidator : AbstractValidator<PlanRequest>
{
    public PlanRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().Must(n => n.Trim().Length >= 3).WithMessage("At least 3 characters.").MaximumLength(120);
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.EndDate).GreaterThanOrEqualTo(x => x.StartDate).When(x => x.EndDate is not null)
            .WithMessage("The end date cannot be before the start date.");
    }
}

/// <summary>One trigger: the maintenance of one kind of asset.</summary>
public sealed class TriggerRequestValidator : AbstractValidator<TriggerRequest>
{
    public const int MaxAssets = 100;

    public TriggerRequestValidator()
    {
        RuleFor(x => x.ChecklistId).GreaterThan(0).WithMessage("Choose a checklist.");
        RuleFor(x => x.EstimatedHours).InclusiveBetween(0.25m, 24m).When(x => x.EstimatedHours is not null)
            .WithMessage("Between 0.25 and 24 hours.");
        RuleFor(x => x.Priority).IsInEnum();
        RuleFor(x => x.Frequency).InclusiveBetween(1, 365).WithMessage("Between 1 and 365.");
        RuleFor(x => x.FrequencyType).IsInEnum();
        RuleFor(x => x.LeadDays).InclusiveBetween(0, 30).WithMessage("Between 0 and 30 days.");
        RuleFor(x => x.Assets).NotEmpty().WithMessage("Choose at least one asset.")
            .Must(a => a.Count <= MaxAssets).WithMessage($"At most {MaxAssets} assets in a trigger.")
            .Must(a => a.Select(x => x.AssetId).Distinct().Count() == a.Count).WithMessage("An asset is listed twice.");
    }
}

/// <summary>A new plan: the plan's rules and its first trigger's.</summary>
public sealed class NewPlanRequestValidator : AbstractValidator<NewPlanRequest>
{
    public NewPlanRequestValidator()
    {
        // the same rules as PlanRequestValidator, on the same field names
        RuleFor(x => x.Name).NotEmpty().Must(n => n.Trim().Length >= 3).WithMessage("At least 3 characters.").MaximumLength(120);
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.EndDate).GreaterThanOrEqualTo(x => x.StartDate).When(x => x.EndDate is not null)
            .WithMessage("The end date cannot be before the start date.");
        RuleFor(x => x.Trigger).NotNull().SetValidator(new TriggerRequestValidator());
        RuleFor(x => x.Trigger.StartDate).GreaterThanOrEqualTo(x => x.StartDate)
            .When(x => x.Trigger is not null).WithMessage("The first due day cannot be before the plan starts.");
        RuleFor(x => x.Trigger.StartDate).LessThanOrEqualTo(x => x.EndDate!.Value)
            .When(x => x.Trigger is not null && x.EndDate is not null).WithMessage("The first due day cannot be after the plan ends.");
    }
}

public sealed class RejectPlanRequestValidator : AbstractValidator<RejectPlanRequest>
{
    public RejectPlanRequestValidator() =>
        RuleFor(x => x.Reason).NotEmpty().Must(r => r.Trim().Length >= 10).WithMessage("At least 10 characters.").MaximumLength(500);
}
