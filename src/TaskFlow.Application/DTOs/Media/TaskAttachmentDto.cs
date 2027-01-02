namespace TaskFlow.Application.DTOs.Media;

public record TaskAttachmentDto(
    Guid Id,
    Guid TaskId,
    string FileName,
    string MimeType,
    bool IsImage,
    long UploadedSizeBytes,
    long? CompressedSizeBytes,
    int? Width,
    int? Height,
    string ProcessingStatus,
    string? FailureReason,
    Guid UploadedById,
    string UploadedByName,
    DateTime CreatedAt
);

public sealed record MediaContentResult(
    Stream? ContentStream,
    string ContentType,
    string FileName,
    string ETag,
    bool IsImmutable,
    bool IsNotModified = false);
