using TaskFlow.Application.Common;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Results;
using TaskFlow.Application.DTOs.Admin;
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

        // Metadata only: never projects task titles, descriptions, comments, or member identities.
        var teams = await _unitOfWork.Teams.ListAsync(
            t => (isSuspended == null || t.IsSuspended == isSuspended.Value) &&
                 (search == null || t.Name.ToLower().Contains(search)),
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
                t.CreatedAt),
            cancellationToken);

        return Result<IReadOnlyList<AdminTeamDto>>.Success(teams);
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
