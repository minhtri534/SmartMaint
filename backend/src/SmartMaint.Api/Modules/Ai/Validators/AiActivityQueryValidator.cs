using FluentValidation;
using SmartMaint.Api.Common.Models;
using SmartMaint.Api.Modules.Ai.Dtos;

namespace SmartMaint.Api.Modules.Ai.Validators;

public sealed class AiActivityQueryValidator : AbstractValidator<AiActivityQuery>
{
    public AiActivityQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, PageRequest.MaxPageSize);
        RuleFor(x => x.Role).IsInEnum();
        RuleFor(x => x.Feature).IsInEnum();
        RuleFor(x => x.To)
            .GreaterThanOrEqualTo(x => x.From).When(x => x.From is not null && x.To is not null)
            .WithMessage("The end day must be on or after the start day.");
    }
}
