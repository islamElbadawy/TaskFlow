using TaskFlow.Domain.Enums;

namespace TaskFlow.Application.Common.Interfaces;

public sealed record ProcessedImageResult(
    byte[] FullWebpBytes,
    byte[] ThumbWebpBytes,
    int Width,
    int Height,
    string Sha256Hex);

public interface IImageProcessor
{
    /// <summary>Validates that the image header decodes cleanly and is within safe pixel limits. Returns an error message or null.</summary>
    string? ValidateImageHeader(byte[] bytes);

    Task<ProcessedImageResult> ProcessAsync(byte[] rawBytes, MediaAssetKind kind, CancellationToken cancellationToken = default);
}
