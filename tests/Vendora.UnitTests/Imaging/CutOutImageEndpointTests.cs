using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SkiaSharp;
using Vendora.BuildingBlocks.Http;
using Vendora.Services.Imaging.Api;
using Vendora.Services.Imaging.Api.Cutouts;

namespace Vendora.UnitTests.Imaging;

public sealed class CutOutImageEndpointTests
{
    private static readonly byte[] Photo = TestImages.Plain(64, 64, SKColors.Red);
    private static readonly float[] Mask = FakeSubjectModel.Mask(new SKRectI(256, 256, 768, 768));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Returns_the_cutout_nothing_or_an_error()
    {
        await using var app = await StartAsync(new FakeSubjectModel(Mask));

        var cutout = await PostAsync(app, Photo);
        Assert.Equal(HttpStatusCode.OK, cutout.StatusCode);
        Assert.Equal("image/webp", cutout.Content.Headers.ContentType!.MediaType);

        var transparent = await PostAsync(app, TestImages.Plain(64, 64, SKColors.Red, transparent: new SKRectI(0, 0, 64, 32)));
        Assert.Equal(HttpStatusCode.NoContent, transparent.StatusCode);

        var damaged = await PostAsync(app, "not an image"u8.ToArray());
        Assert.Equal(HttpStatusCode.BadRequest, damaged.StatusCode);
        Assert.Equal("product_image.unreadable", await ReadCodeAsync(damaged));
    }

    [Fact]
    public async Task Works_on_one_image_while_ten_wait_and_refuses_the_next()
    {
        using var finish = new ManualResetEventSlim();
        var running = 0;
        var mostAtOnce = 0;

        var model = new FakeSubjectModel(Mask, _ =>
        {
            mostAtOnce = Math.Max(mostAtOnce, Interlocked.Increment(ref running));
            finish.Wait(Ct);
            Interlocked.Decrement(ref running);
        });

        await using var app = await StartAsync(model);

        var requests = Enumerable.Range(0, 12).Select(_ => Task.Run(() => PostAsync(app, Photo), Ct)).ToList();

        // Nothing can finish yet, so the first response is the refused one.
        var refused = await await Task.WhenAny(requests).WaitAsync(TimeSpan.FromSeconds(20), Ct);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, refused.StatusCode);

        finish.Set();
        var responses = await Task.WhenAll(requests);

        Assert.Equal(11, responses.Count(response => response.StatusCode == HttpStatusCode.OK));
        Assert.Equal(11, model.Calls);
        Assert.Equal(1, mostAtOnce);
    }

    private static async Task<WebApplication> StartAsync(ISubjectModel model)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddApiLayer();
        builder.Services.AddSingleton(model);

        var app = builder.Build();
        app.UseVendoraProblemDetails();
        app.UseRateLimiter();
        app.MapEndpoints();

        await app.StartAsync(Ct);
        return app;
    }

    private static Task<HttpResponseMessage> PostAsync(WebApplication app, byte[] file) =>
        app.GetTestClient().PostAsync("/internal/images/cutout", new ByteArrayContent(file), Ct);

    private static async Task<string?> ReadCodeAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("code").GetString();
}
