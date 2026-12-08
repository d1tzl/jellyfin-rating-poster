using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using Microsoft.Extensions.Caching.Memory;
using SkiaSharp;

namespace Jellyfin.Plugin.PosterRatings;

public sealed class BadgeRenderer : IDisposable
{
    private readonly SKTypeface _typeface;
    private readonly MemoryCache _cache = new(new MemoryCacheOptions { SizeLimit = 64 * 1024 * 1024 });

    public BadgeRenderer()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(
            "Jellyfin.Plugin.PosterRatings.Fonts.Lato-Bold.ttf")
            ?? throw new InvalidOperationException("Embedded badge font is missing.");
        _typeface = SKTypeface.FromStream(stream)
            ?? throw new InvalidOperationException("Embedded badge font could not be loaded.");
    }

    public byte[]? Render(byte[] source, float rating, bool bottomLeft)
    {
        if (!float.IsFinite(rating) || rating is <= 0 or > 10) return null;
        var key = (Convert.ToHexString(SHA256.HashData(source)), rating, bottomLeft);
        if (_cache.TryGetValue(key, out byte[]? cached)) return cached;
        using var input = new SKMemoryStream(source);
        using var codec = SKCodec.Create(input);
        if (codec is null || codec.Info.Width < 40 || codec.Info.Height < 60
            || (long)codec.Info.Width * codec.Info.Height > 24_000_000) return null;
        using var bitmap = SKBitmap.Decode(codec);
        if (bitmap is null) return null;
        using var canvas = new SKCanvas(bitmap);
        var scale = bitmap.Width / 300f;
        var height = 32f * scale;
        var margin = 9f * scale;
        var text = rating.ToString("0.0", CultureInfo.InvariantCulture);
        using var font = new SKFont(_typeface, 20f * scale);
        using var paint = new SKPaint { IsAntialias = true };
        var textWidth = font.MeasureText(text);
        var width = textWidth + 40f * scale;
        var x = bottomLeft ? margin : bitmap.Width - width - margin;
        var y = bitmap.Height - height - margin;
        paint.Color = new SKColor(12, 15, 20, 225);
        canvas.DrawRoundRect(new SKRect(x, y, x + width, y + height), 7f * scale, 7f * scale, paint);
        using var star = new SKPath();
        var cx = x + 16f * scale;
        var cy = y + height / 2;
        for (var i = 0; i < 10; i++)
        {
            var angle = (float)(-Math.PI / 2 + i * Math.PI / 5);
            var radius = (i % 2 == 0 ? 8.5f : 3.8f) * scale;
            var point = new SKPoint(cx + MathF.Cos(angle) * radius, cy + MathF.Sin(angle) * radius);
            if (i == 0) star.MoveTo(point); else star.LineTo(point);
        }
        star.Close();
        paint.Color = new SKColor(255, 208, 71);
        canvas.DrawPath(star, paint);
        paint.Color = SKColors.White;
        var baseline = cy - (font.Metrics.Ascent + font.Metrics.Descent) / 2;
        canvas.DrawText(text, x + 30f * scale, baseline, SKTextAlign.Left, font, paint);
        canvas.Flush();
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        var result = data?.ToArray();
        if (result is not null && result.Length <= 8 * 1024 * 1024)
            _cache.Set(key, result, new MemoryCacheEntryOptions
            {
                Size = result.Length,
                SlidingExpiration = TimeSpan.FromMinutes(10)
            });
        return result;
    }

    public void Dispose()
    {
        _cache.Dispose();
        _typeface.Dispose();
    }
}
