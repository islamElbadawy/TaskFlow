using SkiaSharp;

namespace TaskFlow.Infrastructure.Services.Email;

/// <summary>
/// Generates and caches a crisp 96x96 PNG of the Taskaty brand mark matching <c>brand-mark.ts</c>
/// for inline embedding in HTML emails via <c>cid:taskaty-logo</c>.
/// </summary>
public static class TaskatyBrandLogo
{
    private static readonly Lazy<byte[]> CachedPng = new(RenderPng);

    public static byte[] GetPngBytes() => CachedPng.Value;

    private static byte[] RenderPng()
    {
        const int size = 96; // 3x scale of the 32x32 SVG viewBox
        const float scale = size / 32f;

        var info = new SKImageInfo(size, size, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var surface = SKSurface.Create(info);
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);

        using (var bgPaint = new SKPaint
        {
            Color = SKColor.Parse("#0d7a72"),
            IsAntialias = true,
            Style = SKPaintStyle.Fill
        })
        {
            var rect = new SKRect(0, 0, size, size);
            canvas.DrawRoundRect(rect, 9f * scale, 9f * scale, bgPaint);
        }

        using (var barPaint = new SKPaint
        {
            Color = SKColors.White,
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 3.6f * scale,
            StrokeCap = SKStrokeCap.Round
        })
        {
            canvas.DrawLine(9f * scale, 22.5f * scale, 9f * scale, 9.5f * scale, barPaint);
            canvas.DrawLine(16f * scale, 22.5f * scale, 16f * scale, 15.5f * scale, barPaint);
            canvas.DrawLine(23f * scale, 22.5f * scale, 23f * scale, 19.5f * scale, barPaint);
        }

        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Png, 100)
            ?? throw new InvalidOperationException("Failed to encode Taskaty brand logo PNG.");
        return data.ToArray();
    }
}
