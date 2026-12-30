using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Results;
using TaskFlow.Application.DTOs.Auth;

namespace TaskFlow.Application.Commands.Users.GoogleLoginCommand;

public class GoogleLoginCommand : ICommand<Result<LoginResponse>>
{
    public string IdToken { get; set; } = string.Empty;
}
