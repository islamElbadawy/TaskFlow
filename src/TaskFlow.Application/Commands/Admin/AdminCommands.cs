using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Results;
using TaskFlow.Application.DTOs.Admin;

namespace TaskFlow.Application.Commands.Admin;

public class SetTeamSuspendedCommand : ICommand<Result<AdminTeamDto>>
{
    public Guid TeamId { get; set; }
    public bool IsSuspended { get; set; }
    public string? Reason { get; set; }
}

public class SetUserActiveCommand : ICommand<Result<AdminUserDto>>
{
    public Guid UserId { get; set; }
    public bool IsActive { get; set; }
}

public class AdminDeleteUserCommand : ICommand<Result<bool>>
{
    public Guid UserId { get; set; }
}

public class BroadcastAnnouncementCommand : ICommand<Result<AnnouncementDto>>
{
    public const string AllActiveUsers = "AllActiveUsers";
    public const string TeamAdminsOnly = "TeamAdminsOnly";

    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string TargetAudience { get; set; } = AllActiveUsers;
    public bool SendEmail { get; set; }
}
