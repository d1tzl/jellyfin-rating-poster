using System.Security.Cryptography;
using System.Text.RegularExpressions;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;

namespace Jellyfin.Plugin.PosterRatings;

/// <summary>Decorates only the HTTP response. Never reads or writes image paths.</summary>
public sealed partial class PosterRatingsMiddleware(
    RequestDelegate next,
    ILibraryManager library,
    BadgeRenderer renderer,
    ILogger<PosterRatingsMiddleware> logger)
{
    private static readonly string[] RequestHeaders =
        ["If-None-Match", "If-Modified-Since", "If-Range", "Range", "Accept-Encoding"];

    public async Task InvokeAsync(HttpContext context)
    {
        var config = Plugin.Instance?.Configuration;
        var match = PosterPath().Match(context.Request.Path.Value ?? "");
        if (config?.Enabled != true || !HttpMethods.IsGet(context.Request.Method)
            || !match.Success || !Guid.TryParse(match.Groups["id"].Value, out var id))
        {
            await next(context);
            return;
        }

        var item = library.GetItemById(id);
        if (!(item is Movie && config.Movies || item is Series && config.Series)
            || item.CommunityRating is not float rating || !float.IsFinite(rating) || rating is <= 0 or > 10)
        {
            await next(context);
            return;
        }

        // Always execute Jellyfin's pipeline, including authorization, even on conditional requests.
        // Ask for a complete, uncompressed source response so its validators cannot hide a changed rating.
        var saved = RequestHeaders.ToDictionary(h => h, h => context.Request.Headers[h]);
        foreach (var header in RequestHeaders) context.Request.Headers.Remove(header);
        var originalBody = context.Response.Body;
        await using var buffer = new MemoryStream();
        context.Response.Body = buffer;
        try
        {
            await next(context);
        }
        finally
        {
            context.Response.Body = originalBody;
            foreach (var (name, value) in saved)
                if (!StringValues.IsNullOrEmpty(value)) context.Request.Headers[name] = value;
        }

        byte[]? output = null;
        if (context.Response.StatusCode == 200 && buffer.Length is > 0 and <= 25 * 1024 * 1024
            && context.Response.ContentType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) == true
            && !context.Response.Headers.ContainsKey("Content-Encoding") && !context.Response.HasStarted)
        {
            try { output = renderer.Render(buffer.ToArray(), rating, config.BottomLeft); }
            catch (Exception ex) { logger.LogWarning(ex, "Could not draw rating for {ItemId}; serving original poster", id); }
        }

        if (output is null)
        {
            buffer.Position = 0;
            await buffer.CopyToAsync(originalBody, context.RequestAborted);
            return;
        }

        var etag = "\"pr-" + Convert.ToHexString(SHA256.HashData(output)) + "\"";
        context.Response.ContentType = "image/png";
        context.Response.Headers.ETag = etag;
        // Revalidate to pick up rating and configuration changes without a metadata refresh.
        context.Response.Headers.CacheControl = "no-cache";
        context.Response.Headers.Remove("Last-Modified");
        context.Response.Headers.Remove("Content-Range");
        context.Response.Headers.Remove("Accept-Ranges");
        context.Response.Headers.Remove("Content-MD5");
        var validators = saved["If-None-Match"].ToString().Split(',').Select(s => s.Trim());
        if (validators.Any(v => v == "*" || v == etag || v == "W/" + etag))
        {
            context.Response.StatusCode = 304;
            context.Response.ContentLength = null;
            return;
        }
        context.Response.ContentLength = output.Length;
        await originalBody.WriteAsync(output, context.RequestAborted);
    }

    // Optional prefixes support reverse-proxy base URLs and the legacy /emby prefix.
    // Also recognize Jellyfin's path-based image-size/cache-tag route. Match its exact
    // shape so unrelated endpoints and non-primary image indexes still pass through.
    [GeneratedRegex(@"(?:^|/)Items/(?<id>[0-9a-fA-F-]{32,36})/Images/Primary(?:/0(?:/[^/]+/[a-z]+/\d+/\d+/\d+(?:\.\d+)?/\d+)?)?/?$", RegexOptions.IgnoreCase)]
    private static partial Regex PosterPath();
}
