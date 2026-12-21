using FluentValidation;
using SmartMaint.Api.Modules.Schedule.Dtos;

namespace SmartMaint.Api.Modules.Schedule.Validators;

public sealed class ScheduleQueryValidator : AbstractValidator<ScheduleQuery>
{
    public ScheduleQueryValidator()
    {
        RuleFor(x => x.From).NotEmpty().WithMessage("Choose the first day.");
        RuleFor(x => x.To).NotEmpty().WithMessage("Choose the last day.")
            .GreaterThanOrEqualTo(x => x.From).WithMessage("The last day must be on or after the first day.")
            .Must((q, to) => to.DayNumber - q.From.DayNumber < ScheduleRules.MaxRangeDays)
            .WithMessage($"At most {ScheduleRules.MaxRangeDays} days.");
        RuleFor(x => x.TechnicianId).GreaterThan(0).When(x => x.TechnicianId is not null);
    }
}

public sealed class SlotSuggestionRequestValidator : AbstractValidator<SlotSuggestionRequest>
{
    public SlotSuggestionRequestValidator()
    {
        RuleFor(x => x.CaseId).NotNull().When(x => x.BuildingId is null).WithMessage("Choose a case or a building.");
        RuleFor(x => x.CaseId).GreaterThan(0).When(x => x.CaseId is not null);
        RuleFor(x => x.BuildingId).GreaterThan(0).When(x => x.BuildingId is not null);
        RuleFor(x => x.SpecialtyId).GreaterThan(0).When(x => x.SpecialtyId is not null);
        RuleFor(x => x.TechnicianId).GreaterThan(0).When(x => x.TechnicianId is not null);
        RuleFor(x => x.DurationHours)
            .InclusiveBetween((decimal)ScheduleRules.MinJob.TotalHours, (decimal)ScheduleRules.MaxJob.TotalHours)
            .When(x => x.DurationHours is not null)
            .WithMessage("Between 30 minutes and 9 hours (one working day).");
    }
}
