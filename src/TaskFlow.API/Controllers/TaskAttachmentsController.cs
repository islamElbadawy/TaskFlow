using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.API.Common;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Results;
using TaskFlow.Application.Services;
using TaskFlow.Domain.Common;

namespace TaskFlow.API.Controllers;

[Authorize]
[ApiController]
[Route("api/teams/{teamId:guid}/tasks/{taskId:guid}/attachments")]
public class TaskAttachmentsController : ControllerBase
{
    private readonly MediaAppService _mediaService;
    private readonly ICurrentUserService _currentUserService;

    public TaskAttachmentsController(MediaAppService mediaService, ICurrentUserService currentUserService)
    {
        _mediaService = mediaService;
        _currentUserService = currentUserService;
    }

    [HttpGet]
    public async Task<IActionResult> List(Guid teamId, Guid taskId, CancellationToken cancellationToken)
    {
        var userId = _currentUserService.UserId;
        if (!userId.HasValue)
            return this.Problem(ErrorType.Unauthorized, "The access token does not identify a user.");

        var result = await _mediaService.ListTaskAttachmentsAsync(teamId, taskId, userId.Value, cancellationToken);
        return this.ToActionResult(result);
    }

    [HttpPost]
    [RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<IActionResult> Upload(Guid teamId, Guid taskId, IFormFile? file,
        CancellationToken cancellationToken)
    {
        var userId = _currentUserService.UserId;
        if (!userId.HasValue)
            return this.Problem(ErrorType.Unauthorized, "The access token does not identify a user.");

        if (file is null || file.Length == 0)
            return this.Problem(ErrorType.Validation, "File is empty.");

        if (file.Length > MediaUploadValidator.MaxDocumentBytes)
            return this.Problem(ErrorType.Validation, $"File exceeds the maximum allowed size ({MediaUploadValidator.MaxDocumentBytes / (1024 * 1024)} MB).");

        await using var stream = file.OpenReadStream();
        using var ms = new MemoryStream((int)Math.Min(file.Length, MediaUploadValidator.MaxDocumentBytes));
        await stream.CopyToAsync(ms, cancellationToken);
        var bytes = ms.TryGetBuffer(out var seg) && seg.Offset == 0 && seg.Count == seg.Array!.Length
            ? seg.Array
            : ms.ToArray();

        var result = await _mediaService.UploadTaskAttachmentAsync(
            teamId, taskId, userId.Value, bytes, file.FileName, file.ContentType, cancellationToken);
        return this.ToActionResult(result);
    }

    [HttpGet("{attachmentId:guid}/content")]
    public async Task<IActionResult> GetContent(
        Guid teamId,
        Guid taskId,
        Guid attachmentId,
        [FromQuery] string? size = null,
        [FromQuery] bool download = false,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUserService.UserId;
        if (!userId.HasValue)
            return this.Problem(ErrorType.Unauthorized, "The access token does not identify a user.");

        var isThumb = string.Equals(size, "thumb", StringComparison.OrdinalIgnoreCase);
        var result = await _mediaService.ResolveTaskAttachmentContentAsync(
            teamId, taskId, attachmentId, userId.Value, isThumb, cancellationToken);
        if (!result.IsSuccess)
            return this.ToActionResult(result);

        var content = result.Data!;
        Response.Headers.XContentTypeOptions = "nosniff";
        if (content.IsImmutable)
        {
            Response.Headers.CacheControl = "private, max-age=31536000, immutable";
            Response.Headers.ETag = content.ETag;
            if (Request.Headers.IfNoneMatch.Any(v => string.Equals(v, content.ETag, StringComparison.Ordinal)))
            {
                await content.ContentStream.DisposeAsync();
                return StatusCode(StatusCodes.Status304NotModified);
            }
        }
        else
        {
            Response.Headers.CacheControl = "no-store";
        }

        if (download)
            return File(content.ContentStream, content.ContentType, content.FileName, enableRangeProcessing: content.IsImmutable);

        return File(content.ContentStream, content.ContentType, enableRangeProcessing: content.IsImmutable);
    }

    [HttpDelete("{attachmentId:guid}")]
    public async Task<IActionResult> Delete(Guid teamId, Guid taskId, Guid attachmentId,
        CancellationToken cancellationToken)
    {
        var userId = _currentUserService.UserId;
        if (!userId.HasValue)
            return this.Problem(ErrorType.Unauthorized, "The access token does not identify a user.");

        var result = await _mediaService.DeleteTaskAttachmentAsync(
            teamId, taskId, attachmentId, userId.Value, cancellationToken);
        return this.ToActionResult(result);
    }
}
