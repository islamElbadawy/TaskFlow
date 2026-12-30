using TaskFlow.Domain.Entities;
using TaskFlow.Domain.Enums;

namespace TaskFlow.Application.Common.Notifications;

public static class WelcomeNotification
{
    public const string Message =
        "Welcome to Taskaty! Create or join a team from your Dashboard, organize tasks on the Kanban Board, attach files to tasks, and personalize your profile photo. Click here anytime to open the quick tour.";

    public static Notification Create(Guid userId) => new()
    {
        UserId = userId,
        Type = NotificationType.Welcome,
        Message = Message,
        IsRead = false,
        CreatedAt = DateTime.UtcNow
    };
}
