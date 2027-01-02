using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using TaskFlow.Application.Common;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Media;
using TaskFlow.Application.Common.Results;
using TaskFlow.Application.Common.Settings;
using TaskFlow.Application.DTOs;
using TaskFlow.Application.DTOs.Media;
using TaskFlow.Domain.Common;
using TaskFlow.Domain.Entities;
using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Interfaces;

namespace TaskFlow.Application.Services;

public sealed class MediaAppService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMediaStorage _storage;
    private readonly IImageProcessor _imageProcessor;
    private readonly IMediaProcessingSignal _signal;
    private readonly IOptions<MediaSettings> _settings;

    public MediaAppService(
        IUnitOfWork unitOfWork,
        IMediaStorage storage,
        IImageProcessor imageProcessor,
        IMediaProcessingSignal signal,
        IOptions<MediaSettings> settings)
    {
        _unitOfWork = unitOfWork;
        _storage = storage;
        _imageProcessor = imageProcessor;
        _signal = signal;
        _settings = settings;
    }

    public async Task<Result<UserDto>> UploadAvatarAsync(
        Guid userId,
        byte[] bytes,
        string? fileName,
        string? contentType,
        CancellationToken cancellationToken = default)
    {
        var validation = MediaUploadValidator.Validate(bytes, contentType, allowPdf: false);
        if (!validation.IsValid || validation.Format is null)
            return Result<UserDto>.Validation(validation.ErrorMessage ?? "Invalid image file.");

        var headerError = _imageProcessor.ValidateImageHeader(bytes);
        if (headerError is not null)
            return Result<UserDto>.Validation(headerError);

        var user = await _unitOfWork.Users.GetByIdAsync(userId, cancellationToken);
        if (user is null)
            return Result<UserDto>.NotFound("User not found.");

        var format = validation.Format.Value;
        var asset = new MediaAsset
        {
            Kind = MediaAssetKind.UserAvatar,
            UserId = userId,
            UploadedByUserId = userId,
            OriginalFileName = MediaUploadValidator.SanitizeFileName(fileName, format),
            MimeType = MediaUploadValidator.ToCanonicalMimeType(format),
            IsImage = true,
            UploadedSizeBytes = bytes.Length,
            ProcessingStatus = MediaProcessingStatus.Pending
        };

        var tempPath = await _storage.SaveRawTempAsync(asset.Id, bytes, cancellationToken);
        asset.PendingTempPath = tempPath;

        var previousAvatarId = user.AvatarMediaId;
        await _unitOfWork.MediaAssets.AddAsync(asset, cancellationToken);
        user.AvatarMediaId = asset.Id;
        await _unitOfWork.Users.UpdateAsync(user, cancellationToken);

        try
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            await _storage.TryDeleteRawTempAsync(tempPath, CancellationToken.None);
            throw;
        }

        if (previousAvatarId is { } oldId && oldId != asset.Id)
            await DeleteAssetRecordAndFilesAsync(oldId, cancellationToken);

        await _signal.EnqueueAsync(asset.Id, cancellationToken);
        return Result<UserDto>.Success(ToUserDto(user));
    }

    public async Task<Result<UserDto>> DeleteAvatarAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await _unitOfWork.Users.GetByIdAsync(userId, cancellationToken);
        if (user is null)
            return Result<UserDto>.NotFound("User not found.");

        var previousAvatarId = user.AvatarMediaId;
        user.AvatarMediaId = null;
        await _unitOfWork.Users.UpdateAsync(user, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        if (previousAvatarId is { } oldId)
            await DeleteAssetRecordAndFilesAsync(oldId, cancellationToken);

        return Result<UserDto>.Success(ToUserDto(user));
    }

    public async Task<Result<MediaContentResult>> ResolveAvatarContentAsync(
        Guid assetId, bool isThumb, string? ifNoneMatch = null, CancellationToken cancellationToken = default)
    {
        var asset = (await _unitOfWork.MediaAssets.ListAsync(
            a => a.Id == assetId && a.Kind == MediaAssetKind.UserAvatar,
            a => new MediaAssetMeta(
                a.Id, a.ProcessingStatus, a.StorageKey, a.ThumbStorageKey, a.PendingTempPath,
                a.Sha256, a.IsImage, a.MimeType, a.OriginalFileName, a.FailureReason),
            cancellationToken)).SingleOrDefault();
        if (asset is null)
            return Result<MediaContentResult>.NotFound("Avatar not found.");

        return await ResolveAssetContentCoreAsync(asset, isThumb, ifNoneMatch, cancellationToken);
    }

    public async Task<Result<IReadOnlyList<TaskAttachmentDto>>> ListTaskAttachmentsAsync(
        Guid teamId, Guid taskId, Guid actorId, CancellationToken cancellationToken = default)
    {
        var accessCheck = await CheckTaskViewAccessAsync(teamId, taskId, actorId, cancellationToken);
        if (!accessCheck.IsSuccess)
            return Result<IReadOnlyList<TaskAttachmentDto>>.Failure(accessCheck.ErrorMessage ?? "Forbidden", accessCheck.ErrorType);

        var items = await _unitOfWork.MediaAssets.ListAsync(
            a => a.TaskId == taskId && a.Kind == MediaAssetKind.TaskAttachment,
            a => new TaskAttachmentDto(
                a.Id,
                a.TaskId!.Value,
                a.OriginalFileName,
                a.MimeType,
                a.IsImage,
                a.UploadedSizeBytes,
                a.CompressedSizeBytes,
                a.Width,
                a.Height,
                a.ProcessingStatus.ToString(),
                a.FailureReason,
                a.UploadedByUserId,
                a.UploadedByUser.FirstName + " " + a.UploadedByUser.LastName,
                a.CreatedAt),
            cancellationToken);

        return Result<IReadOnlyList<TaskAttachmentDto>>.Success(
            items.OrderByDescending(i => i.CreatedAt).ToList());
    }

    public async Task<Result<TaskAttachmentDto>> UploadTaskAttachmentAsync(
        Guid teamId,
        Guid taskId,
        Guid actorId,
        byte[] bytes,
        string? fileName,
        string? contentType,
        CancellationToken cancellationToken = default)
    {
        var accessCheck = await CheckTaskViewAccessAsync(teamId, taskId, actorId, cancellationToken);
        if (!accessCheck.IsSuccess)
            return Result<TaskAttachmentDto>.Failure(accessCheck.ErrorMessage ?? "Forbidden", accessCheck.ErrorType);

        var maxCount = Math.Max(1, _settings.Value.MaxAttachmentsPerTask);
        var existingCount = await _unitOfWork.MediaAssets.CountAsync(
            a => a.TaskId == taskId && a.Kind == MediaAssetKind.TaskAttachment, cancellationToken);
        if (existingCount >= maxCount)
            return Result<TaskAttachmentDto>.Validation($"A task can have at most {maxCount} attachments.");

        var validation = MediaUploadValidator.Validate(bytes, contentType, allowPdf: true);
        if (!validation.IsValid || validation.Format is null)
            return Result<TaskAttachmentDto>.Validation(validation.ErrorMessage ?? "Invalid file.");

        var format = validation.Format.Value;
        var isImage = MediaUploadValidator.IsImageFormat(format);
        if (isImage)
        {
            var headerError = _imageProcessor.ValidateImageHeader(bytes);
            if (headerError is not null)
                return Result<TaskAttachmentDto>.Validation(headerError);
        }

        var safeName = MediaUploadValidator.SanitizeFileName(fileName, format);
        var canonicalMime = MediaUploadValidator.ToCanonicalMimeType(format);

        var asset = new MediaAsset
        {
            Kind = MediaAssetKind.TaskAttachment,
            TaskId = taskId,
            UploadedByUserId = actorId,
            OriginalFileName = safeName,
            MimeType = canonicalMime,
            IsImage = isImage,
            UploadedSizeBytes = bytes.Length,
            ProcessingStatus = isImage ? MediaProcessingStatus.Pending : MediaProcessingStatus.Ready
        };

        string? tempPath = null;
        string? savedPdfKey = null;

        if (isImage)
        {
            tempPath = await _storage.SaveRawTempAsync(asset.Id, bytes, cancellationToken);
            asset.PendingTempPath = tempPath;
        }
        else
        {
            var sha = Convert.ToHexStringLower(SHA256.HashData(bytes));
            savedPdfKey = $"attachments/{sha}.pdf";
            await _storage.SaveObjectAsync(savedPdfKey, bytes, cancellationToken);
            asset.MarkReady(savedPdfKey, thumbStorageKey: null, bytes.Length, width: null, height: null, sha, "application/pdf");
        }

        var uploader = await _unitOfWork.Users.GetByIdAsync(actorId, cancellationToken);
        var uploaderName = uploader is not null ? $"{uploader.FirstName} {uploader.LastName}".Trim() : string.Empty;

        await _unitOfWork.MediaAssets.AddAsync(asset, cancellationToken);
        await _unitOfWork.TaskActivities.AddAsync(TaskActivity.Create(
            taskId,
            actorId,
            string.IsNullOrWhiteSpace(uploaderName) ? "Unknown" : uploaderName,
            TaskActivityActions.AttachmentUploaded,
            toValue: asset.OriginalFileName), cancellationToken);
        try
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            if (tempPath is not null)
                await _storage.TryDeleteRawTempAsync(tempPath, CancellationToken.None);
            throw;
        }

        if (isImage)
            await _signal.EnqueueAsync(asset.Id, cancellationToken);

        return Result<TaskAttachmentDto>.Success(new TaskAttachmentDto(
            asset.Id,
            taskId,
            asset.OriginalFileName,
            asset.MimeType,
            asset.IsImage,
            asset.UploadedSizeBytes,
            asset.CompressedSizeBytes,
            asset.Width,
            asset.Height,
            asset.ProcessingStatus.ToString(),
            asset.FailureReason,
            asset.UploadedByUserId,
            uploaderName,
            asset.CreatedAt));
    }

    public async Task<Result<MediaContentResult>> ResolveTaskAttachmentContentAsync(
        Guid teamId,
        Guid taskId,
        Guid attachmentId,
        Guid actorId,
        bool isThumb,
        string? ifNoneMatch = null,
        CancellationToken cancellationToken = default)
    {
        var accessCheck = await CheckTaskViewAccessAsync(teamId, taskId, actorId, cancellationToken);
        if (!accessCheck.IsSuccess)
            return Result<MediaContentResult>.Failure(accessCheck.ErrorMessage ?? "Forbidden", accessCheck.ErrorType);

        var asset = (await _unitOfWork.MediaAssets.ListAsync(
            a => a.Id == attachmentId && a.TaskId == taskId && a.Kind == MediaAssetKind.TaskAttachment,
            a => new MediaAssetMeta(
                a.Id, a.ProcessingStatus, a.StorageKey, a.ThumbStorageKey, a.PendingTempPath,
                a.Sha256, a.IsImage, a.MimeType, a.OriginalFileName, a.FailureReason),
            cancellationToken)).SingleOrDefault();
        if (asset is null)
            return Result<MediaContentResult>.NotFound("Attachment not found.");

        return await ResolveAssetContentCoreAsync(asset, isThumb && asset.IsImage, ifNoneMatch, cancellationToken);
    }

    public async Task<Result<bool>> DeleteTaskAttachmentAsync(
        Guid teamId,
        Guid taskId,
        Guid attachmentId,
        Guid actorId,
        CancellationToken cancellationToken = default)
    {
        var task = await _unitOfWork.TasksItems.GetByIdAsync(taskId, cancellationToken);
        if (task is null || task.TeamId != teamId)
            return Result<bool>.NotFound("Task not found.");

        var access = await _unitOfWork.GetTeamAccessAsync(teamId, actorId, cancellationToken);
        if (access is null)
            return Result<bool>.Forbidden(TeamAccessExtensions.NotTeamMemberMessage);
        if (access.Value.IsSuspended)
            return Result<bool>.Forbidden(TeamAccessExtensions.SuspendedMessage(access.Value.SuspensionReason));

        var asset = await _unitOfWork.MediaAssets.FirstOrDefaultAsync(
            a => a.Id == attachmentId && a.TaskId == taskId && a.Kind == MediaAssetKind.TaskAttachment,
            cancellationToken);
        if (asset is null)
            return Result<bool>.NotFound("Attachment not found.");

        if (asset.UploadedByUserId != actorId && !task.CanBeEditedBy(actorId, access.Value.Role))
            return Result<bool>.Forbidden("You do not have permission to delete this attachment.");

        var actorName = (await _unitOfWork.Users.ListAsync(
            u => u.Id == actorId, u => u.FirstName + " " + u.LastName, cancellationToken)).SingleOrDefault() ?? "Unknown";
        await _unitOfWork.TaskActivities.AddAsync(TaskActivity.Create(
            taskId,
            actorId,
            actorName,
            TaskActivityActions.AttachmentDeleted,
            fromValue: asset.OriginalFileName), cancellationToken);

        await DeleteAssetRecordAndFilesAsync(asset.Id, cancellationToken);
        return Result<bool>.Success(true);
    }

    private sealed record MediaAssetMeta(
        Guid Id,
        MediaProcessingStatus ProcessingStatus,
        string? StorageKey,
        string? ThumbStorageKey,
        string? PendingTempPath,
        string? Sha256,
        bool IsImage,
        string MimeType,
        string OriginalFileName,
        string? FailureReason);

    private static bool ETagMatches(string? ifNoneMatch, string etag)
    {
        if (string.IsNullOrWhiteSpace(ifNoneMatch))
            return false;

        foreach (var raw in ifNoneMatch.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (raw == "*" || string.Equals(raw, etag, StringComparison.Ordinal))
                return true;
        }
        return false;
    }

    private async Task<Result<MediaContentResult>> ResolveAssetContentCoreAsync(
        MediaAssetMeta asset, bool isThumb, string? ifNoneMatch, CancellationToken cancellationToken)
    {
        if (asset.ProcessingStatus == MediaProcessingStatus.Ready)
        {
            var etag = $"\"{(asset.Sha256 ?? asset.Id.ToString("N"))}-{(isThumb ? "t" : "f")}\"";
            var fileName = asset.IsImage && asset.MimeType == "image/webp"
                ? Path.ChangeExtension(asset.OriginalFileName, ".webp")
                : asset.OriginalFileName;

            if (ETagMatches(ifNoneMatch, etag))
                return Result<MediaContentResult>.Success(new(null, asset.MimeType, fileName, etag, IsImmutable: true, IsNotModified: true));

            var key = isThumb && !string.IsNullOrEmpty(asset.ThumbStorageKey)
                ? asset.ThumbStorageKey
                : asset.StorageKey;
            if (string.IsNullOrEmpty(key))
                return Result<MediaContentResult>.NotFound("Media file not found.");

            var stream = await _storage.OpenReadObjectStreamAsync(key, cancellationToken);
            if (stream is null)
                return Result<MediaContentResult>.NotFound("Media file not found.");

            return Result<MediaContentResult>.Success(new(stream, asset.MimeType, fileName, etag, IsImmutable: true));
        }

        if (asset.ProcessingStatus is MediaProcessingStatus.Pending or MediaProcessingStatus.Processing)
        {
            var tempStream = await _storage.OpenReadRawTempStreamAsync(asset.PendingTempPath, cancellationToken);
            if (tempStream is not null)
            {
                return Result<MediaContentResult>.Success(
                    new(tempStream, asset.MimeType, asset.OriginalFileName, $"\"{asset.Id:N}-tmp\"", IsImmutable: false));
            }
            return Result<MediaContentResult>.NotFound("Media is still being processed.");
        }

        return Result<MediaContentResult>.NotFound(asset.FailureReason ?? "Media processing failed.");
    }

    private async Task<Result<TaskItem>> CheckTaskViewAccessAsync(
        Guid teamId, Guid taskId, Guid actorId, CancellationToken cancellationToken)
    {
        var task = await _unitOfWork.TasksItems.GetByIdAsync(taskId, cancellationToken);
        if (task is null || task.TeamId != teamId)
            return Result<TaskItem>.NotFound("Task not found.");

        var access = await _unitOfWork.GetTeamAccessAsync(teamId, actorId, cancellationToken);
        if (access is null)
            return Result<TaskItem>.Forbidden(TeamAccessExtensions.NotTeamMemberMessage);
        if (access.Value.IsSuspended)
            return Result<TaskItem>.Forbidden(TeamAccessExtensions.SuspendedMessage(access.Value.SuspensionReason));

        if (!task.CanBeViewedBy(actorId, access.Value.Role))
            return Result<TaskItem>.Forbidden("You do not have permission to view this task.");

        return Result<TaskItem>.Success(task);
    }

    private async Task DeleteAssetRecordAndFilesAsync(Guid assetId, CancellationToken cancellationToken)
    {
        var asset = await _unitOfWork.MediaAssets.GetByIdAsync(assetId, cancellationToken);
        if (asset is null)
            return;

        var tempPath = asset.PendingTempPath;
        var sha = asset.Sha256;
        var storageKey = asset.StorageKey;
        var thumbKey = asset.ThumbStorageKey;

        await _unitOfWork.MediaAssets.DeleteAsync(asset, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        await _storage.TryDeleteRawTempAsync(tempPath, CancellationToken.None);

        if (!string.IsNullOrEmpty(sha))
        {
            var otherRefs = await _unitOfWork.MediaAssets.CountAsync(a => a.Sha256 == sha, cancellationToken);
            if (otherRefs == 0)
            {
                await _storage.DeleteObjectIfExistsAsync(storageKey, CancellationToken.None);
                await _storage.DeleteObjectIfExistsAsync(thumbKey, CancellationToken.None);
            }
        }
    }

    private static UserDto ToUserDto(User user) => new(
        Id: user.Id,
        FirstName: user.FirstName,
        LastName: user.LastName,
        FullName: $"{user.FirstName} {user.LastName}",
        Email: user.Email,
        IsActive: user.IsActive,
        CreatedAt: user.CreatedAt,
        HasPassword: user.HasPassword,
        IsSuperAdmin: user.IsSuperAdmin,
        AvatarUrl: MediaUrls.Avatar(user.AvatarMediaId));
}
