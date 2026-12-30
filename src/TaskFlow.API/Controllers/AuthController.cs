using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using TaskFlow.API.Common;
using TaskFlow.Application.Commands.Users;
using TaskFlow.Application.Commands.Users.auth;
using TaskFlow.Application.Commands.Users.GoogleLoginCommand;
using TaskFlow.Application.Commands.Users.LoginCommand;
using TaskFlow.Application.Commands.Users.PasswordReset;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Results;
using TaskFlow.Application.Common.Settings;
using TaskFlow.Application.DTOs.Auth;

namespace TaskFlow.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly ICommandDispatcher _commandDispatcher;
    private readonly ICurrentUserService _currentUserService;
    private readonly GoogleAuthSettings _googleSettings;

    public AuthController(
        ICommandDispatcher commandDispatcher,
        ICurrentUserService currentUserService,
        IOptions<GoogleAuthSettings> googleSettings)
    {
        _commandDispatcher = commandDispatcher;
        _currentUserService = currentUserService;
        _googleSettings = googleSettings.Value;
    }

    /// <summary>Public auth provider configuration discovered by the SPA at runtime (no secrets exposed).</summary>
    [HttpGet("providers")]
    [AllowAnonymous]
    public IActionResult Providers() => Ok(new
    {
        isSuccess = true,
        data = new
        {
            google = new
            {
                enabled = _googleSettings.IsConfigured,
                clientId = _googleSettings.IsConfigured ? _googleSettings.ClientId : null
            }
        }
    });

    [HttpPost("register")]
    [EnableRateLimiting(RateLimiting.AuthPolicy)]
    public async Task<IActionResult> Register([FromBody] RegisterUserCommand command)
    {
        var result = await _commandDispatcher.DispatchAsync(command, HttpContext.RequestAborted);
        return this.ToActionResult(result);
    }

    [HttpPost("login")]
    [EnableRateLimiting(RateLimiting.AuthPolicy)]
    public async Task<IActionResult> Login([FromBody] LoginCommand command)
    {
        var result = await _commandDispatcher.DispatchAsync(command, HttpContext.RequestAborted);
        return this.ToActionResult(result);
    }

    [HttpPost("google")]
    [EnableRateLimiting(RateLimiting.AuthPolicy)]
    public async Task<IActionResult> GoogleLogin([FromBody] GoogleLoginCommand command)
    {
        var result = await _commandDispatcher.DispatchAsync(command, HttpContext.RequestAborted);
        return this.ToActionResult(result);
    }

    [AllowAnonymous]
    [HttpPost("forgot-password")]
    [EnableRateLimiting(RateLimiting.AuthPolicy)]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordCommand command)
    {
        var result = await _commandDispatcher.DispatchAsync(command, HttpContext.RequestAborted);
        return this.ToActionResult(result);
    }

    [AllowAnonymous]
    [HttpPost("reset-password")]
    [EnableRateLimiting(RateLimiting.AuthPolicy)]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordCommand command)
    {
        var result = await _commandDispatcher.DispatchAsync(command, HttpContext.RequestAborted);
        return this.ToActionResult(result);
    }

    [Authorize]
    [HttpPost("change-password")]
    [EnableRateLimiting(RateLimiting.AuthPolicy)]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
    {
        var userId = _currentUserService.UserId;
        if (!userId.HasValue)
            return this.Problem(ErrorType.Unauthorized, "The access token does not identify a user.");

        var command = new ChangePassowrdCommand
        {
            UserId = userId.Value,
            CurrentPassword = request.CurrentPassword,
            NewPassword = request.NewPassword
        };

        var result = await _commandDispatcher.DispatchAsync(command, HttpContext.RequestAborted);
        return this.ToActionResult(result);
    }
}
