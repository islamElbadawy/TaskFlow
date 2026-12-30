using FluentValidation;
using TaskFlow.Application.Commands.Teams;
using TaskFlow.Domain.Enums;

namespace TaskFlow.Application.Validators;

public class CreateTeamCommandValidator : AbstractValidator<CreateTeamCommand>
{
    public CreateTeamCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Team name is required").MaximumLength(120);
        RuleFor(x => x.Description).NotNull().MaximumLength(500);
    }
}

public class UpdateTeamCommandValidator : AbstractValidator<UpdateTeamCommand>
{
    public UpdateTeamCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Team name is required").MaximumLength(120);
        RuleFor(x => x.Description).NotNull().MaximumLength(500);
    }
}

public class AddTeamMemberCommandValidator : AbstractValidator<AddTeamMemberCommand>
{
    public AddTeamMemberCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().WithMessage("Email is required")
            .EmailAddress().WithMessage("Valid email is required").MaximumLength(255);
        RuleFor(x => x.Role).NotEmpty().WithMessage("Role is required")
            .IsEnumName(typeof(TeamRole), caseSensitive: false)
            .WithMessage("Role must be one of: Member, Manager, Admin");
    }
}

public class UpdateTeamMemberRoleCommandValidator : AbstractValidator<UpdateTeamMemberRoleCommand>
{
    public UpdateTeamMemberRoleCommandValidator()
    {
        RuleFor(x => x.Role).NotEmpty().WithMessage("Role is required")
            .IsEnumName(typeof(TeamRole), caseSensitive: false)
            .WithMessage("Role must be one of: Member, Manager, Admin");
    }
}
