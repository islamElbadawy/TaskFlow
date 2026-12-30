namespace TaskFlow.Application.Common.Media;

public static class MediaUrls
{
    public const string AvatarRoutePrefix = "/api/media/avatars/";

    public static string? Avatar(Guid? avatarMediaId) =>
        avatarMediaId is { } id ? $"{AvatarRoutePrefix}{id:D}" : null;
}
