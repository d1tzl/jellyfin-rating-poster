using System.Net;
using System.Security.Cryptography;
using Jellyfin.Plugin.PosterRatings;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using SkiaSharp;
using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace PosterRatings.Tests;

public sealed class ResponseTests : IDisposable
{
    private readonly Guid _id = Guid.NewGuid();
    private readonly Movie _movie = new() { CommunityRating = 8.2f };
    private readonly Plugin _plugin;
    private readonly byte[] _source;
    private int _upstreamCalls;
    private readonly string _temp = Path.Combine(Path.GetTempPath(), "poster-ratings-test-" + Guid.NewGuid());

    public ResponseTests()
    {
        Directory.CreateDirectory(_temp);
        var paths = new Mock<IApplicationPaths>();
        paths.SetupGet(p => p.PluginsPath).Returns(_temp);
        paths.SetupGet(p => p.PluginConfigurationsPath).Returns(_temp);
        var serializer = new Mock<IXmlSerializer>();
        serializer.Setup(s => s.DeserializeFromFile(typeof(PluginConfiguration), It.IsAny<string>()))
            .Returns(new PluginConfiguration());
        _plugin = new Plugin(paths.Object, serializer.Object);
        using var bitmap = new SKBitmap(300, 450);
        bitmap.Erase(SKColors.CornflowerBlue);
        using var image = SKImage.FromBitmap(bitmap);
        using var encoded = image.Encode(SKEncodedImageFormat.Jpeg, 90);
        _source = encoded.ToArray();
    }

    private TestServer Server(int status = 200, byte[]? bytes = null, bool sendFile = false)
    {
        var library = new Mock<ILibraryManager>();
        library.Setup(l => l.GetItemById(_id)).Returns(_movie);
        return new TestServer(new WebHostBuilder().ConfigureServices(services =>
        {
            services.AddSingleton(library.Object);
            services.AddSingleton<BadgeRenderer>();
            services.AddLogging();
        }).Configure(app =>
        {
            app.UseMiddleware<PosterRatingsMiddleware>();
            app.Run(async context =>
            {
                _upstreamCalls++;
                context.Response.StatusCode = status;
                context.Response.ContentType = "image/jpeg";
                context.Response.Headers.ETag = "\"original\"";
                var body = bytes ?? _source;
                context.Response.ContentLength = body.Length;
                if (sendFile)
                {
                    var path = Path.Combine(_temp, "original.jpg");
                    await File.WriteAllBytesAsync(path, body);
                    await context.Response.SendFileAsync(path);
                }
                else await context.Response.Body.WriteAsync(body);
            });
        }));
    }

    private string Url => $"/Items/{_id:N}/Images/Primary?maxWidth=300";

    [Theory]
    [InlineData("/Items/{id}/Images/Primary?fillHeight=270&fillWidth=180&quality=96&tag=poster-tag")]
    [InlineData("/Items/{id}/Images/Primary/0?maxWidth=180&tag=poster-tag")]
    [InlineData("/Items/{id}/Images/Primary/0/poster-tag/webp/180/270/0/0")]
    [InlineData("/jellyfin/Items/{id}/Images/Primary/0/poster-tag/jpg/180/270/12.5/0")]
    public async Task BrowsingRoutesAndPhysicalFileResponsesReceiveBadge(string url)
    {
        using var server = Server(sendFile: true);
        using var response = await server.CreateClient().GetAsync(url.Replace("{id}", _id.ToString("N")));
        Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
        Assert.StartsWith("\"pr-", response.Headers.ETag?.Tag);
        Assert.NotEqual(_source, await response.Content.ReadAsByteArrayAsync());
        Assert.Equal(_source, await File.ReadAllBytesAsync(Path.Combine(_temp, "original.jpg")));
    }

    [Fact]
    public async Task DrawsBottomRightWithoutChangingSourceAndSetsCorrectHeaders()
    {
        var hash = SHA256.HashData(_source);
        using var server = Server();
        using var response = await server.CreateClient().GetAsync(Url);
        var output = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(output.Length, response.Content.Headers.ContentLength);
        Assert.True(response.Headers.CacheControl?.NoCache);
        Assert.Equal(hash, SHA256.HashData(_source));
        using var original = SKBitmap.Decode(_source);
        using var decorated = SKBitmap.Decode(output);
        Assert.Equal(original.GetPixel(50, 50), decorated.GetPixel(50, 50));
        Assert.NotEqual(original.GetPixel(250, 425), decorated.GetPixel(250, 425));
    }

    [Fact]
    public async Task RevalidatesAfterUpstreamAndChangesWhenRatingChanges()
    {
        using var server = Server();
        using var client = server.CreateClient();
        using var first = await client.GetAsync(Url);
        var etag = first.Headers.ETag;
        client.DefaultRequestHeaders.IfNoneMatch.Add(etag!);
        using var same = await client.GetAsync(Url);
        Assert.Equal(HttpStatusCode.NotModified, same.StatusCode);
        Assert.Empty(await same.Content.ReadAsByteArrayAsync());
        _movie.CommunityRating = 9.1f;
        using var changed = await client.GetAsync(Url);
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.NotEqual(etag, changed.Headers.ETag);
        Assert.Equal(3, _upstreamCalls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0f)]
    [InlineData(11f)]
    [InlineData(float.NaN)]
    public async Task MissingOrInvalidRatingPassesThrough(float? rating)
    {
        _movie.CommunityRating = rating;
        using var server = Server();
        using var response = await server.CreateClient().GetAsync(Url);
        Assert.Equal(_source, await response.Content.ReadAsByteArrayAsync());
    }

    [Theory]
    [InlineData("/Items/other/Images/Primary")]
    [InlineData("/Items/{id}/Images/Backdrop")]
    [InlineData("/Items/{id}/Images/Primary/1")]
    [InlineData("/Items/{id}/Images/Primary/something")]
    public async Task OtherEndpointsPassThrough(string path)
    {
        using var server = Server();
        using var response = await server.CreateClient().GetAsync(path.Replace("{id}", _id.ToString("N")));
        Assert.Equal(_source, await response.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task DisableImmediatelyRestoresOriginal()
    {
        _plugin.Configuration.Enabled = false;
        using var server = Server();
        using var response = await server.CreateClient().GetAsync(Url);
        Assert.Equal(_source, await response.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task DoesNotReplaceErrorResponses()
    {
        using var server = Server(401);
        using var response = await server.CreateClient().GetAsync(Url);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(_source, await response.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task InvalidImageFailsOpen()
    {
        byte[] invalid = [1, 2, 3];
        using var server = Server(bytes: invalid);
        using var response = await server.CreateClient().GetAsync(Url);
        Assert.Equal(invalid, await response.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task SupportsBaseUrlAndBottomLeft()
    {
        _plugin.Configuration.BottomLeft = true;
        using var server = Server();
        using var response = await server.CreateClient().GetAsync("/jellyfin" + Url);
        using var original = SKBitmap.Decode(_source);
        using var decorated = SKBitmap.Decode(await response.Content.ReadAsByteArrayAsync());
        Assert.NotEqual(original.GetPixel(40, 425), decorated.GetPixel(40, 425));
        Assert.Equal(original.GetPixel(260, 425), decorated.GetPixel(260, 425));
    }

    public void Dispose() => Directory.Delete(_temp, recursive: true);
}
