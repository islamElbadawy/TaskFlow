using TaskFlow.Application.Common.Interfaces;

namespace TaskFlow.Application.Common;

public static class CurrentUserExtensions
{
    public const string NoActorMessage = "The access token does not identify a user.";

    /// <summary>The caller's user id from the token; false when missing.</summary>
    public static bool TryGetUserId(this ICurrentUserService currentUser, out Guid userId)
    {
        userId = currentUser.UserId ?? Guid.Empty;
        return currentUser.UserId.HasValue;
    }
}
