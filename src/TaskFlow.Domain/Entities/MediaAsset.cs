using TaskFlow.Domain.Common;
using TaskFlow.Domain.Enums;

namespace TaskFlow.Domain.Entities;

/// <summary>Uploaded user avatar or task attachment metadata. Binary payloads live behind <c>IMediaStorage</c>.</summary>
public class MediaAsset : BaseEntity
{
    public MediaAssetKind Kind { get; set; }
    public Guid? UserId { get; set; }
    public User? User { get; set; }
    public Guid? TaskId { get; set; }
    public TaskItem? Task { get; set; }
    public Guid UploadedByUserId { get; set; }
    public User UploadedByUser { get; set; } = null!;

    public string OriginalFileName { get; set; } = string.Empty;
    public string MimeType { get; set; } = string.Empty;
    public bool IsImage { get; set; }
    public long UploadedSizeBytes { get; set; }
    public long? CompressedSizeBytes { get; set; }
    public int? Width { get; set; }
    public int? Height { get; set; }

    public string? StorageKey { get; set; }
    public string? ThumbStorageKey { get; set; }
    public string? Sha256 { get; set; }
    public string? PendingTempPath { get; set; }

    public MediaProcessingStatus ProcessingStatus { get; set; } = MediaProcessingStatus.Pending;
    public string? FailureReason { get; set; }

    public void MarkProcessing()
    {
        if (ProcessingStatus == MediaProcessingStatus.Pending)
            ProcessingStatus = MediaProcessingStatus.Processing;
    }

    public void MarkReady(
        string storageKey,
        string? thumbStorageKey,
        long compressedSizeBytes,
        int? width,
        int? height,
        string sha256,
        string mimeType)
    {
        StorageKey = storageKey;
        ThumbStorageKey = thumbStorageKey;
        CompressedSizeBytes = compressedSizeBytes;
        Width = width;
        Height = height;
        Sha256 = sha256;
        MimeType = mimeType;
        ProcessingStatus = MediaProcessingStatus.Ready;
        FailureReason = null;
        PendingTempPath = null;
    }

    public void MarkFailed(string reason)
    {
        ProcessingStatus = MediaProcessingStatus.Failed;
        FailureReason = string.IsNullOrWhiteSpace(reason) ? "Media processing failed." : reason.Trim();
        PendingTempPath = null;
    }
}
