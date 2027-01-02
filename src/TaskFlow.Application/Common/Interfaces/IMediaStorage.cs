namespace TaskFlow.Application.Common.Interfaces;

/// <summary>
/// Storage abstraction for user avatars and task attachments.
/// Backed by <c>LocalFileMediaStorage</c> today and swap-ready for S3 / object storage later.
/// </summary>
public interface IMediaStorage
{
    Task<string> SaveRawTempAsync(Guid assetId, byte[] bytes, CancellationToken cancellationToken = default);
    Task<byte[]?> ReadRawTempAsync(string? tempPath, CancellationToken cancellationToken = default);
    Task<Stream?> OpenReadRawTempStreamAsync(string? tempPath, CancellationToken cancellationToken = default);
    Task TryDeleteRawTempAsync(string? tempPath, CancellationToken cancellationToken = default);
    Task SaveObjectAsync(string storageKey, byte[] bytes, CancellationToken cancellationToken = default);
    Task<byte[]?> ReadObjectAsync(string storageKey, CancellationToken cancellationToken = default);
    Task<Stream?> OpenReadObjectStreamAsync(string storageKey, CancellationToken cancellationToken = default);
    Task DeleteObjectIfExistsAsync(string? storageKey, CancellationToken cancellationToken = default);
}
