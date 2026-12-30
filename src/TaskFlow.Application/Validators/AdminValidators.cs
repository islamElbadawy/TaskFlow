using FluentValidation;
using TaskFlow.Application.Commands.Admin;

namespace TaskFlow.Application.Validators;

public class SetTeamSuspendedCommandValidator : AbstractValidator<SetTeamSuspendedCommand>
{
    public SetTeamSuspendedCommandValidator()
    {
        When(x => x.IsSuspended, () =>
        {
            RuleFor(x => x.Reason)
                .NotEmpty().WithMessage("A suspension reason is required.")
                .MinimumLength(3).WithMessage("Suspension reason must be at least 3 characters.")
                .MaximumLength(300);
        });
    }
}

public class BroadcastAnnouncementCommandValidator : AbstractValidator<BroadcastAnnouncementCommand>
{
    public BroadcastAnnouncementCommandValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Title is required.")
            .MaximumLength(150);

        RuleFor(x => x.Message)
            .NotEmpty().WithMessage("Message is required.")
            .MaximumLength(1000);

        RuleFor(x => x.TargetAudience)
            .Must(a => a is BroadcastAnnouncementCommand.AllActiveUsers or BroadcastAnnouncementCommand.TeamAdminsOnly)
            .WithMessage("TargetAudience must be one of: AllActiveUsers, TeamAdminsOnly");
    }
}
