using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.API.Common;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Results;
using TaskFlow.Application.Services;
using TaskFlow.Domain.Common;

namespace TaskFlow.API.Controllers;

[ApiController]
public class MediaController : ControllerBase
{
    private readonly MediaAppService _mediaService;
    private readonly ICurrentUserService _currentUserService;

    public MediaController(MediaAppService mediaService, ICurrentUserService currentUserService)
    {
        _mediaService = mediaService;
        _currentUserService = currentUserService;
    }

    [Authorize]
    [HttpPut("api/users/me/avatar")]
    [RequestSizeLimit(8 * 1024 * 1024)]
    public async Task<IActionResult> UploadAvatar(IFormFile? file, CancellationToken cancellationToken)
    {
        var userId = _currentUserService.UserId;
        if (!userId.HasValue)
            return this.Problem(ErrorType.Unauthorized, "The access token does not identify a user.");

        if (file is null || file.Length == 0)
            return this.Problem(ErrorType.Validation, "File is empty.");

        if (file.Length > MediaUploadValidator.MaxImageBytes)
            return this.Problem(ErrorType.Validation, $"File exceeds the maximum allowed size ({MediaUploadValidator.MaxImageBytes / (1024 * 1024)} MB).");

        await using var stream = file.OpenReadStream();
        using var ms = new MemoryStream((int)Math.Min(file.Length, MediaUploadValidator.MaxImageBytes));
        await stream.CopyToAsync(ms, cancellationToken);
        var bytes = ms.TryGetBuffer(out var seg) && seg.Offset == 0 && seg.Count == seg.Array!.Length
            ? seg.Array
            : ms.ToArray();

        var result = await _mediaService.UploadAvatarAsync(
            userId.Value, bytes, file.FileName, file.ContentType, cancellationToken);
        return this.ToActionResult(result);
    }

    [Authorize]
    [HttpDelete("api/users/me/avatar")]
    public async Task<IActionResult> DeleteAvatar(CancellationToken cancellationToken)
    {
        var userId = _currentUserService.UserId;
        if (!userId.HasValue)
            return this.Problem(ErrorType.Unauthorized, "The access token does not identify a user.");

        var result = await _mediaService.DeleteAvatarAsync(userId.Value, cancellationToken);
        return this.ToActionResult(result);
    }

    [AllowAnonymous]
    [HttpGet("api/media/avatars/{id:guid}")]
    public async Task<IActionResult> GetAvatar(Guid id, [FromQuery] string? size = null,
        CancellationToken cancellationToken = default)
    {
        var isThumb = !string.Equals(size, "full", StringComparison.OrdinalIgnoreCase);
        var result = await _mediaService.ResolveAvatarContentAsync(id, isThumb, cancellationToken);
        if (!result.IsSuccess)
            return this.ToActionResult(result);

        var content = result.Data!;
        Response.Headers.XContentTypeOptions = "nosniff";
        if (content.IsImmutable)
        {
            Response.Headers.CacheControl = "public, max-age=31536000, immutable";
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

        return File(content.ContentStream, content.ContentType, enableRangeProcessing: content.IsImmutable);
    }
}
