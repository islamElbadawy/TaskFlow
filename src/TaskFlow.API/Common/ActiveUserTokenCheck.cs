using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using TaskFlow.Application.Common;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Domain.Interfaces;

namespace TaskFlow.API.Common;

/// <summary>
/// Runs after a JWT's signature and lifetime are valid (JwtBearerEvents.OnTokenValidated): the token's user must still
/// exist, be active, and have the same security stamp as when the token was issued, otherwise the request is 401.
/// Results are briefly cached per (userId, securityStamp) via <see cref="IUserAuthCache"/> and invalidated immediately
/// on password change, reset, deactivation, or account deletion.
/// </summary>
public static class ActiveUserTokenCheck
{
    public static async Task ValidateAsync(TokenValidatedContext context)
    {
        if (!Guid.TryParse(context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            context.Fail("The access token does not identify a user.");
            return;
        }

        // Tokens issued before the stamp existed have no stamp claim and are rejected: those users log in again.
        if (!Guid.TryParse(context.Principal?.FindFirstValue(TaskFlowClaims.SecurityStamp), out var securityStamp))
        {
            context.Fail("The access token has no security stamp.");
            return;
        }

        var authCache = context.HttpContext.RequestServices.GetRequiredService<IUserAuthCache>();
        var isValid = await authCache.IsTokenValidAsync(
            userId,
            securityStamp,
            ct =>
            {
                var users = context.HttpContext.RequestServices.GetRequiredService<IUnitOfWork>().Users;
                return users.AnyAsync(u => u.Id == userId && u.IsActive && u.SecurityStamp == securityStamp, ct);
            },
            context.HttpContext.RequestAborted);
        if (!isValid)
            context.Fail("The user account is inactive, no longer exists, or its access tokens were revoked.");
    }
}
