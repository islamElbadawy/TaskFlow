using Microsoft.AspNetCore.SignalR;
using TaskFlow.API.Hubs;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.DTOs;

namespace TaskFlow.API.Services;

/// <summary>Pushes notifications and team-scoped board change events to explicit recipient users.</summary>
public class RealTimeNotifier : IRealTimeNotifier
{
    private readonly IHubContext<NotificationHub, INotificationClient> _hubContext;

    public RealTimeNotifier(IHubContext<NotificationHub, INotificationClient> hubContext)
    {
        _hubContext = hubContext;
    }

    public Task SendAsync(Guid userId, NotificationDto notification) =>
        _hubContext.Clients.User(userId.ToString()).ReceiveNotification(notification);

    public async Task NotifyBoardChangedAsync(BoardChangeDto change, IEnumerable<Guid>? targetUserIds = null)
    {
        if (targetUserIds is null)
            return;

        var recipients = targetUserIds
            .Where(id => id != Guid.Empty && id != change.ActorId)
            .Select(id => id.ToString())
            .Distinct()
            .ToList();

        if (recipients.Count > 0)
            await _hubContext.Clients.Users(recipients).BoardChanged(change);
    }
}
