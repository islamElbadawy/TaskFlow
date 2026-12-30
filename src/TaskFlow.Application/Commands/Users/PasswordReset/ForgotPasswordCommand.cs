using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Results;

namespace TaskFlow.Application.Commands.Users.PasswordReset;

public class ForgotPasswordCommand : ICommand<Result<bool>>
{
    public string Email { get; set; } = string.Empty;
}
