using System.Security.Cryptography;
using SkiaSharp;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Domain.Enums;

namespace TaskFlow.Infrastructure.Services.Media;

/// <summary>
/// Ported from Uhda's SkiaSharpImageProcessor: validates image headers safely,
/// auto-orients per EXIF tag, strips all EXIF/GPS metadata by redrawing onto a clean bitmap,
/// and encodes WebP full + thumbnail images.
/// </summary>
public sealed class SkiaSharpImageProcessor : IImageProcessor
{
    public const int MaxDimensionLimit = 10_000;
    public const long MaxPixelCount = 40_000_000;

    private static readonly SKSamplingOptions HighQualitySampling = new(SKFilterMode.Linear, SKMipmapMode.Linear);

    public string? ValidateImageHeader(byte[] bytes)
    {
        try
        {
            using var ms = new MemoryStream(bytes, writable: false);
            using var codec = SKCodec.Create(ms);
            if (codec is null)
                return "Image file is corrupted or unreadable.";

            var info = codec.Info;
            if (info.Width <= 0 || info.Height <= 0)
                return "Image dimensions are invalid.";

            if (info.Width > MaxDimensionLimit || info.Height > MaxDimensionLimit
                || (long)info.Width * info.Height > MaxPixelCount)
            {
                return $"Image dimensions exceed the maximum allowed limit ({MaxDimensionLimit}px).";
            }

            return null;
        }
        catch
        {
            return "Image file is corrupted or unreadable.";
        }
    }

    public Task<ProcessedImageResult> ProcessAsync(
        byte[] rawBytes, MediaAssetKind kind, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var ms = new MemoryStream(rawBytes, writable: false);
        using var codec = SKCodec.Create(ms)
            ?? throw new InvalidDataException("Unable to decode image stream.");

        var origin = codec.EncodedOrigin;
        var targetMaxEdge = kind == MediaAssetKind.UserAvatar ? 512 : 1600;
        using var decoded = DecodeScaled(codec, targetMaxEdge * 2)
            ?? throw new InvalidDataException("Unable to decode image bitmap.");

        using var orientedBitmap = origin == SKEncodedOrigin.TopLeft ? null : ApplyOrientation(decoded, origin);
        var oriented = orientedBitmap ?? decoded;

        SKBitmap mainBitmap;
        SKBitmap thumbBitmap;

        if (kind == MediaAssetKind.UserAvatar)
        {
            mainBitmap = BuildSquareCover(oriented, 512);
            thumbBitmap = BuildSquareCover(oriented, 128);
        }
        else
        {
            mainBitmap = ResizeToMaxEdge(oriented, 1600);
            thumbBitmap = BuildSquareCover(oriented, 320);
        }

        using (mainBitmap)
        using (thumbBitmap)
        {
            var fullWebp = EncodeWebp(mainBitmap, 85);
            var thumbWebp = EncodeWebp(thumbBitmap, kind == MediaAssetKind.UserAvatar ? 82 : 80);
            var sha256 = Convert.ToHexStringLower(SHA256.HashData(fullWebp));

            return Task.FromResult(new ProcessedImageResult(
                fullWebp,
                thumbWebp,
                mainBitmap.Width,
                mainBitmap.Height,
                sha256));
        }
    }

    private static SKBitmap? DecodeScaled(SKCodec codec, int maxDecodeEdge)
    {
        var info = codec.Info;
        var longest = Math.Max(info.Width, info.Height);
        if (longest > maxDecodeEdge)
        {
            var scale = (float)maxDecodeEdge / longest;
            var scaledSize = codec.GetScaledDimensions(scale);
            if (scaledSize.Width > 0 && scaledSize.Height > 0 &&
                (scaledSize.Width < info.Width || scaledSize.Height < info.Height))
            {
                var targetInfo = new SKImageInfo(scaledSize.Width, scaledSize.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
                var scaledBitmap = new SKBitmap(targetInfo);
                var result = codec.GetPixels(targetInfo, scaledBitmap.GetPixels());
                if (result is SKCodecResult.Success or SKCodecResult.IncompleteInput)
                    return scaledBitmap;

                scaledBitmap.Dispose();
            }
        }

        return SKBitmap.Decode(codec);
    }

    private static SKBitmap ApplyOrientation(SKBitmap source, SKEncodedOrigin origin)
    {
        var swapAxes = origin is SKEncodedOrigin.LeftTop
            or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom
            or SKEncodedOrigin.LeftBottom;

        var width = swapAxes ? source.Height : source.Width;
        var height = swapAxes ? source.Width : source.Height;

        var cleanInfo = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        var target = new SKBitmap(cleanInfo);
        using var canvas = new SKCanvas(target);
        canvas.Clear(SKColors.Transparent);

        switch (origin)
        {
            case SKEncodedOrigin.TopRight:
                canvas.Scale(-1, 1, width / 2f, height / 2f);
                break;
            case SKEncodedOrigin.BottomRight:
                canvas.RotateDegrees(180, width / 2f, height / 2f);
                break;
            case SKEncodedOrigin.BottomLeft:
                canvas.Scale(1, -1, width / 2f, height / 2f);
                break;
            case SKEncodedOrigin.LeftTop:
                canvas.Translate(width, 0);
                canvas.RotateDegrees(90);
                canvas.Scale(-1, 1, source.Width / 2f, 0);
                break;
            case SKEncodedOrigin.RightTop:
                canvas.Translate(width, 0);
                canvas.RotateDegrees(90);
                break;
            case SKEncodedOrigin.RightBottom:
                canvas.Translate(0, height);
                canvas.RotateDegrees(270);
                canvas.Scale(-1, 1, source.Width / 2f, 0);
                break;
            case SKEncodedOrigin.LeftBottom:
                canvas.Translate(0, height);
                canvas.RotateDegrees(270);
                break;
        }

        using var image = SKImage.FromBitmap(source);
        canvas.DrawImage(image, 0, 0, HighQualitySampling);
        canvas.Flush();
        return target;
    }

    private static SKBitmap ResizeToMaxEdge(SKBitmap source, int maxEdge)
    {
        var longest = Math.Max(source.Width, source.Height);
        if (longest <= maxEdge)
            return CopyCleanBitmap(source, source.Width, source.Height);

        var scale = (double)maxEdge / longest;
        var targetW = Math.Max(1, (int)Math.Round(source.Width * scale));
        var targetH = Math.Max(1, (int)Math.Round(source.Height * scale));
        return CopyCleanBitmap(source, targetW, targetH);
    }

    private static SKBitmap CopyCleanBitmap(SKBitmap source, int width, int height)
    {
        var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        var target = new SKBitmap(info);
        using var canvas = new SKCanvas(target);
        canvas.Clear(SKColors.Transparent);
        using var image = SKImage.FromBitmap(source);
        canvas.DrawImage(image, new SKRect(0, 0, width, height), HighQualitySampling);
        canvas.Flush();
        return target;
    }

    private static SKBitmap BuildSquareCover(SKBitmap source, int boxSize)
    {
        var info = new SKImageInfo(boxSize, boxSize, SKColorType.Rgba8888, SKAlphaType.Premul);
        var thumb = new SKBitmap(info);
        using var canvas = new SKCanvas(thumb);
        canvas.Clear(SKColors.Transparent);

        var scale = Math.Max((float)boxSize / source.Width, (float)boxSize / source.Height);
        var drawW = source.Width * scale;
        var drawH = source.Height * scale;
        var left = (boxSize - drawW) / 2f;
        var top = (boxSize - drawH) / 2f;

        using var image = SKImage.FromBitmap(source);
        canvas.DrawImage(image, new SKRect(left, top, left + drawW, top + drawH), HighQualitySampling);
        canvas.Flush();
        return thumb;
    }

    private static byte[] EncodeWebp(SKBitmap bitmap, int quality)
    {
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Webp, quality)
            ?? throw new InvalidOperationException("Failed to encode image to WebP.");
        return data.ToArray();
    }
}
