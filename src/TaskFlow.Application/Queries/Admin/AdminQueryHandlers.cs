using TaskFlow.Application.Common;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Results;
using TaskFlow.Application.DTOs.Admin;
using TaskFlow.Application.DTOs.Pagination;
using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Interfaces;

namespace TaskFlow.Application.Queries.Admin;

public class GetAdminTeamsQueryHandler : IQueryHandler<GetAdminTeamsQuery, Result<IReadOnlyList<AdminTeamDto>>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;

    public GetAdminTeamsQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUserService)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
    }

    public async Task<Result<IReadOnlyList<AdminTeamDto>>> HandleAsync(GetAdminTeamsQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.TryGetUserId(out var actorId))
            return Result<IReadOnlyList<AdminTeamDto>>.Unauthorized(CurrentUserExtensions.NoActorMessage);

        if (!await _unitOfWork.IsSuperAdminAsync(actorId, cancellationToken))
            return Result<IReadOnlyList<AdminTeamDto>>.Forbidden(TeamAccessExtensions.SuperAdminForbiddenMessage);

        var search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim().ToLower();
        var isSuspended = query.IsSuspended;

        // Metadata only: never projects task titles, descriptions, or comments.
        var teams = await _unitOfWork.Teams.ListAsync(
            t => (isSuspended == null || t.IsSuspended == isSuspended.Value) &&
                 (search == null ||
                  t.Name.ToLower().Contains(search) ||
                  (t.CreatedBy != null &&
                   ((t.CreatedBy.FirstName + " " + t.CreatedBy.LastName).ToLower().Contains(search) ||
                    t.CreatedBy.Email.ToLower().Contains(search)))),
            orderBy: t => t.CreatedAt,
            descending: true,
            skip: 0,
            take: 200,
            selector: t => new AdminTeamDto(
                t.Id,
                t.Name,
                t.IsSuspended,
                t.SuspensionReason,
                t.SuspendedAt,
                t.Members.Count,
                t.Tasks.Count,
                t.CreatedAt,
                t.CreatedByUserId,
                t.CreatedBy != null ? t.CreatedBy.FirstName + " " + t.CreatedBy.LastName : null,
                t.CreatedBy != null ? t.CreatedBy.Email : null),
            cancellationToken);

        return Result<IReadOnlyList<AdminTeamDto>>.Success(teams);
    }
}

public class GetAdminTeamDetailQueryHandler : IQueryHandler<GetAdminTeamDetailQuery, Result<AdminTeamDetailDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;

    public GetAdminTeamDetailQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUserService)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
    }

    public async Task<Result<AdminTeamDetailDto>> HandleAsync(GetAdminTeamDetailQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.TryGetUserId(out var actorId))
            return Result<AdminTeamDetailDto>.Unauthorized(CurrentUserExtensions.NoActorMessage);

        if (!await _unitOfWork.IsSuperAdminAsync(actorId, cancellationToken))
            return Result<AdminTeamDetailDto>.Forbidden(TeamAccessExtensions.SuperAdminForbiddenMessage);

        var team = (await _unitOfWork.Teams.ListAsync(
            t => t.Id == query.TeamId,
            t => new
            {
                t.Id,
                t.Name,
                t.Description,
                t.IsSuspended,
                t.SuspensionReason,
                t.SuspendedAt,
                SuspendedByName = t.SuspendedBy != null ? t.SuspendedBy.FirstName + " " + t.SuspendedBy.LastName : null,
                t.CreatedByUserId,
                CreatedByName = t.CreatedBy != null ? t.CreatedBy.FirstName + " " + t.CreatedBy.LastName : null,
                CreatedByEmail = t.CreatedBy != null ? t.CreatedBy.Email : null,
                MemberCount = t.Members.Count,
                TaskCount = t.Tasks.Count,
                t.CreatedAt
            },
            cancellationToken)).SingleOrDefault();

        if (team is null)
            return Result<AdminTeamDetailDto>.NotFound(TeamAccessExtensions.TeamNotFoundMessage);

        var members = await _unitOfWork.TeamMembers.ListAsync(
            m => m.TeamId == query.TeamId,
            orderBy: q => q
                .OrderBy(m => m.Role == TeamRole.Admin ? 0 : m.Role == TeamRole.Manager ? 1 : 2)
                .ThenBy(m => m.CreatedAt),
            skip: 0,
            take: 500,
            selector: m => new AdminTeamMemberDto(
                m.UserId,
                m.User.FirstName + " " + m.User.LastName,
                m.User.Email,
                m.Role.ToString(),
                m.User.IsActive,
                m.User.IsSuperAdmin,
                m.User.AvatarMediaId != null ? "/api/media/avatars/" + m.User.AvatarMediaId.Value.ToString() : null,
                m.CreatedAt),
            cancellationToken);

        return Result<AdminTeamDetailDto>.Success(new AdminTeamDetailDto(
            team.Id,
            team.Name,
            team.Description,
            team.IsSuspended,
            team.SuspensionReason,
            team.SuspendedAt,
            team.SuspendedByName,
            team.CreatedByUserId,
            team.CreatedByName,
            team.CreatedByEmail,
            team.MemberCount,
            team.TaskCount,
            team.CreatedAt,
            members));
    }
}

public class GetAdminUsersQueryHandler : IQueryHandler<GetAdminUsersQuery, Result<PaginatedList<AdminUserDto>>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;

    public GetAdminUsersQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUserService)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
    }

    public async Task<Result<PaginatedList<AdminUserDto>>> HandleAsync(GetAdminUsersQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.TryGetUserId(out var actorId))
            return Result<PaginatedList<AdminUserDto>>.Unauthorized(CurrentUserExtensions.NoActorMessage);

        if (!await _unitOfWork.IsSuperAdminAsync(actorId, cancellationToken))
            return Result<PaginatedList<AdminUserDto>>.Forbidden(TeamAccessExtensions.SuperAdminForbiddenMessage);

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim().ToLower();
        var isActive = query.IsActive;

        System.Linq.Expressions.Expression<Func<Domain.Entities.User, bool>> filter = u =>
            (isActive == null || u.IsActive == isActive.Value) &&
            (search == null ||
             u.FirstName.ToLower().Contains(search) ||
             u.LastName.ToLower().Contains(search) ||
             (u.FirstName + " " + u.LastName).ToLower().Contains(search) ||
             u.Email.ToLower().Contains(search));

        var totalCount = await _unitOfWork.Users.CountAsync(filter, cancellationToken);
        var items = await _unitOfWork.Users.ListAsync(
            filter,
            orderBy: q => q.OrderByDescending(u => u.CreatedAt).ThenByDescending(u => u.Id),
            skip: (page - 1) * pageSize,
            take: pageSize,
            selector: u => new AdminUserDto(
                u.Id,
                u.FirstName,
                u.LastName,
                u.FirstName + " " + u.LastName,
                u.Email,
                u.IsActive,
                u.IsSuperAdmin,
                u.PasswordHash != null && u.PasswordHash != "",
                u.GoogleId != null && u.GoogleId != "",
                u.AvatarMediaId != null ? "/api/media/avatars/" + u.AvatarMediaId.Value.ToString() : null,
                u.TeamMemberships.Count,
                u.CreatedTeams.Count,
                u.CreatedAt),
            cancellationToken);

        var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
        return Result<PaginatedList<AdminUserDto>>.Success(
            new PaginatedList<AdminUserDto>(items.ToList(), page, pageSize, totalCount, totalPages));
    }
}

public class GetAuditLogsQueryHandler : IQueryHandler<GetAuditLogsQuery, Result<PaginatedList<AuditLogDto>>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;

    public GetAuditLogsQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUserService)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
    }

    public async Task<Result<PaginatedList<AuditLogDto>>> HandleAsync(GetAuditLogsQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.TryGetUserId(out var actorId))
            return Result<PaginatedList<AuditLogDto>>.Unauthorized(CurrentUserExtensions.NoActorMessage);

        if (!await _unitOfWork.IsSuperAdminAsync(actorId, cancellationToken))
            return Result<PaginatedList<AuditLogDto>>.Forbidden(TeamAccessExtensions.SuperAdminForbiddenMessage);

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var action = string.IsNullOrWhiteSpace(query.Action) ? null : query.Action.Trim();
        var targetType = string.IsNullOrWhiteSpace(query.TargetType) ? null : query.TargetType.Trim();
        var search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim().ToLower();

        System.Linq.Expressions.Expression<Func<Domain.Entities.AuditLog, bool>> filter = a =>
            (action == null || a.Action == action) &&
            (targetType == null || a.TargetType == targetType) &&
            (search == null ||
             a.ActorName.ToLower().Contains(search) ||
             a.ActorEmail.ToLower().Contains(search) ||
             a.Action.ToLower().Contains(search) ||
             (a.TargetLabel != null && a.TargetLabel.ToLower().Contains(search)) ||
             (a.Details != null && a.Details.ToLower().Contains(search)));

        var totalCount = await _unitOfWork.AuditLogs.CountAsync(filter, cancellationToken);
        var items = await _unitOfWork.AuditLogs.ListAsync(
            filter,
            orderBy: q => q.OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id),
            skip: (page - 1) * pageSize,
            take: pageSize,
            selector: a => new AuditLogDto(
                a.Id,
                a.ActorUserId,
                a.ActorName,
                a.ActorEmail,
                a.Action,
                a.TargetType,
                a.TargetId,
                a.TargetLabel,
                a.Details,
                a.CreatedAt),
            cancellationToken);

        var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
        return Result<PaginatedList<AuditLogDto>>.Success(
            new PaginatedList<AuditLogDto>(items.ToList(), page, pageSize, totalCount, totalPages));
    }
}

public class GetAnnouncementsQueryHandler : IQueryHandler<GetAnnouncementsQuery, Result<IReadOnlyList<AnnouncementDto>>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;

    public GetAnnouncementsQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUserService)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
    }

    public async Task<Result<IReadOnlyList<AnnouncementDto>>> HandleAsync(GetAnnouncementsQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.TryGetUserId(out var actorId))
            return Result<IReadOnlyList<AnnouncementDto>>.Unauthorized(CurrentUserExtensions.NoActorMessage);

        if (!await _unitOfWork.IsSuperAdminAsync(actorId, cancellationToken))
            return Result<IReadOnlyList<AnnouncementDto>>.Forbidden(TeamAccessExtensions.SuperAdminForbiddenMessage);

        var items = await _unitOfWork.SystemAnnouncements.ListAsync(
            null,
            orderBy: a => a.CreatedAt,
            descending: true,
            skip: 0,
            take: 50,
            selector: a => new AnnouncementDto(
                a.Id,
                a.Title,
                a.Message,
                a.TargetAudience,
                a.SendEmail,
                a.RecipientCount,
                a.CreatedBy != null ? a.CreatedBy.FirstName + " " + a.CreatedBy.LastName : null,
                a.CreatedAt),
            cancellationToken);

        return Result<IReadOnlyList<AnnouncementDto>>.Success(items);
    }
}
