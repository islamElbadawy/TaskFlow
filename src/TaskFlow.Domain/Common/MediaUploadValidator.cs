using System.Text;

namespace TaskFlow.Domain.Common;

public enum DetectedMediaFormat
{
    Jpeg,
    Png,
    WebP,
    Pdf
}

public readonly record struct MediaValidationResult(
    bool IsValid,
    DetectedMediaFormat? Format,
    string? ErrorMessage);

/// <summary>
/// Ported from Uhda's MediaUploadValidator: strict magic-byte detection, size caps,
/// MIME-mismatch check, and explicit SVG/HTML/XML rejection.
/// </summary>
public static class MediaUploadValidator
{
    public const int MaxImageBytes = 5 * 1024 * 1024;
    public const int MaxDocumentBytes = 10 * 1024 * 1024;

    public static bool IsImageFormat(DetectedMediaFormat format) =>
        format is DetectedMediaFormat.Jpeg or DetectedMediaFormat.Png or DetectedMediaFormat.WebP;

    public static string ToCanonicalMimeType(DetectedMediaFormat format) => format switch
    {
        DetectedMediaFormat.Jpeg => "image/jpeg",
        DetectedMediaFormat.Png => "image/png",
        DetectedMediaFormat.WebP => "image/webp",
        DetectedMediaFormat.Pdf => "application/pdf",
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, null)
    };

    public static MediaValidationResult Validate(ReadOnlySpan<byte> bytes, string? declaredMimeType, bool allowPdf)
    {
        if (bytes.IsEmpty)
            return new(false, null, "File is empty.");

        var maxAllowed = allowPdf ? MaxDocumentBytes : MaxImageBytes;
        if (bytes.Length > maxAllowed)
            return new(false, null, $"File exceeds the maximum allowed size ({maxAllowed / (1024 * 1024)} MB).");

        var normalizedMime = NormalizeMime(declaredMimeType);
        if (IsForbiddenMime(normalizedMime, allowPdf))
            return new(false, null, allowPdf
                ? "Only PNG, JPG, WebP images and PDF documents are allowed."
                : "Only PNG, JPG and WebP images are allowed.");

        if (StartsWithMarkupOrScript(bytes))
            return new(false, null, "Markup, SVG, and script files are not allowed.");

        var detected = DetectByMagicBytes(bytes);
        if (detected is null || (!allowPdf && detected == DetectedMediaFormat.Pdf))
            return new(false, null, allowPdf
                ? "Unsupported or corrupted file format. Allowed: PNG, JPG, WebP, PDF."
                : "Unsupported or corrupted image format. Allowed: PNG, JPG, WebP.");

        if (IsImageFormat(detected.Value) && bytes.Length > MaxImageBytes)
            return new(false, null, $"Images must be at most {MaxImageBytes / (1024 * 1024)} MB.");

        if (!string.IsNullOrEmpty(normalizedMime) && !MatchesMime(detected.Value, normalizedMime))
            return new(false, null, "File content does not match the declared content type.");

        return new(true, detected.Value, null);
    }

    public static string SanitizeFileName(string? fileName, DetectedMediaFormat format)
    {
        var ext = format switch
        {
            DetectedMediaFormat.Jpeg => ".jpg",
            DetectedMediaFormat.Png => ".png",
            DetectedMediaFormat.WebP => ".webp",
            DetectedMediaFormat.Pdf => ".pdf",
            _ => ".bin"
        };

        if (string.IsNullOrWhiteSpace(fileName))
            return $"file{ext}";

        var baseName = Path.GetFileName(fileName.Trim());
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new StringBuilder(baseName.Length);
        foreach (var ch in baseName)
        {
            if (Array.IndexOf(invalid, ch) >= 0 || char.IsControl(ch))
                continue;
            cleaned.Append(ch);
        }

        var result = cleaned.ToString().Trim();
        if (string.IsNullOrWhiteSpace(result))
            return $"file{ext}";

        if (result.Length > 200)
        {
            var currentExt = Path.GetExtension(result);
            var maxStem = Math.Max(1, 200 - currentExt.Length);
            result = result[..maxStem] + currentExt;
        }

        return result;
    }

    private static string NormalizeMime(string? declaredMimeType)
    {
        if (string.IsNullOrWhiteSpace(declaredMimeType))
            return string.Empty;

        var semi = declaredMimeType.IndexOf(';');
        var raw = semi >= 0 ? declaredMimeType[..semi] : declaredMimeType;
        return raw.Trim().ToLowerInvariant();
    }

    private static bool IsForbiddenMime(string mime, bool allowPdf)
    {
        if (mime.Length == 0 || mime == "application/octet-stream")
            return false;

        if (mime is "image/jpeg" or "image/jpg" or "image/pjpeg" or "image/png" or "image/webp")
            return false;

        if (allowPdf && mime == "application/pdf")
            return false;

        return true;
    }

    private static bool MatchesMime(DetectedMediaFormat detected, string mime)
    {
        if (mime == "application/octet-stream")
            return true;

        return detected switch
        {
            DetectedMediaFormat.Jpeg => mime is "image/jpeg" or "image/jpg" or "image/pjpeg",
            DetectedMediaFormat.Png => mime == "image/png",
            DetectedMediaFormat.WebP => mime == "image/webp",
            DetectedMediaFormat.Pdf => mime == "application/pdf",
            _ => false
        };
    }

    private static DetectedMediaFormat? DetectByMagicBytes(ReadOnlySpan<byte> bytes)
    {
        // JPEG: FF D8 FF
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
            return DetectedMediaFormat.Jpeg;

        // PNG: 89 50 4E 47 0D 0A 1A 0A
        if (bytes.Length >= 8
            && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47
            && bytes[4] == 0x0D && bytes[5] == 0x0A && bytes[6] == 0x1A && bytes[7] == 0x0A)
        {
            return DetectedMediaFormat.Png;
        }

        // WebP: "RIFF" + 4 size bytes + "WEBP"
        if (bytes.Length >= 12
            && bytes[0] == (byte)'R' && bytes[1] == (byte)'I' && bytes[2] == (byte)'F' && bytes[3] == (byte)'F'
            && bytes[8] == (byte)'W' && bytes[9] == (byte)'E' && bytes[10] == (byte)'B' && bytes[11] == (byte)'P')
        {
            return DetectedMediaFormat.WebP;
        }

        // PDF: "%PDF-"
        if (bytes.Length >= 5
            && bytes[0] == (byte)'%' && bytes[1] == (byte)'P' && bytes[2] == (byte)'D'
            && bytes[3] == (byte)'F' && bytes[4] == (byte)'-')
        {
            return DetectedMediaFormat.Pdf;
        }

        return null;
    }

    private static bool StartsWithMarkupOrScript(ReadOnlySpan<byte> bytes)
    {
        var sample = bytes[..Math.Min(bytes.Length, 512)];
        if (sample.Length >= 3 && sample[0] == 0xEF && sample[1] == 0xBB && sample[2] == 0xBF)
            sample = sample[3..];

        var text = Encoding.UTF8.GetString(sample).TrimStart();
        if (text.Length == 0)
            return false;

        return text.StartsWith('<')
            || text.Contains("<svg", StringComparison.OrdinalIgnoreCase)
            || text.Contains("<html", StringComparison.OrdinalIgnoreCase)
            || text.Contains("<script", StringComparison.OrdinalIgnoreCase)
            || text.Contains("<!doctype", StringComparison.OrdinalIgnoreCase)
            || text.Contains("<?xml", StringComparison.OrdinalIgnoreCase);
    }
}
