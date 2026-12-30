using FluentValidation;
using TaskFlow.Application.Commands.Users.GoogleLoginCommand;

namespace TaskFlow.Application.Validators;

public class GoogleLoginCommandValidator : AbstractValidator<GoogleLoginCommand>
{
    public GoogleLoginCommandValidator()
    {
        RuleFor(x => x.IdToken)
            .NotEmpty().WithMessage("Google ID token is required.")
            .MaximumLength(4096);
    }
}
