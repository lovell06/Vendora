using System.Net;
using System.Net.Http.Json;
using Vendora.BuildingBlocks.Results;
using Vendora.Services.Catalog.Application.Products;
using Vendora.Services.Catalog.Infrastructure.Clients;
using Vendora.TestSupport;

namespace Vendora.UnitTests.Catalog;

public sealed class HttpImageBackgroundRemoverTests
{
    private static readonly byte[] File = [1, 2, 3];
    private static readonly ProductImageUpload Image = new(() => new MemoryStream(File), "image/jpeg", File.Length);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Sends_the_file_and_returns_the_cutout()
    {
        var result = await RemoveAsync(async (request, ct) =>
        {
            Assert.Equal("/internal/images/cutout", request.RequestUri!.AbsolutePath);
            Assert.Equal("image/jpeg", request.Content!.Headers.ContentType!.MediaType);
            Assert.Equal(File, await request.Content.ReadAsByteArrayAsync(ct));

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([7, 8]) };
        });

        Assert.Equal([7, 8], result.Value!);
    }

    [Fact]
    public async Task No_content_means_the_background_is_transparent_already()
    {
        var result = await RemoveAsync(Answer(HttpStatusCode.NoContent));

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value);
    }

    [Fact]
    public async Task Problem_with_the_image_is_passed_on()
    {
        var result = await RemoveAsync((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            Content = JsonContent.Create(new { code = "product_image.no_subject" })
        }));

        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("product_image.no_subject", result.Error.Code);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task Any_other_answer_is_unavailable(HttpStatusCode status)
    {
        AssertUnavailable(await RemoveAsync(Answer(status)));
    }

    [Fact]
    public async Task Imaging_that_is_off_is_unavailable()
    {
        AssertUnavailable(await RemoveAsync((_, _) => throw new HttpRequestException("Connection refused")));
    }

    [Fact]
    public async Task Imaging_that_takes_too_long_is_unavailable()
    {
        AssertUnavailable(await RemoveAsync(NeverAnswer, timeout: TimeSpan.FromMilliseconds(50)));
    }

    [Fact]
    public async Task Caller_that_leaves_is_not_an_error_of_imaging()
    {
        using var caller = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => RemoveAsync(NeverAnswer, ct: caller.Token));
    }

    private static void AssertUnavailable(Result<byte[]?> result)
    {
        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Unavailable, result.Error.Type);
        Assert.Equal("product_image.cutout_unavailable", result.Error.Code);
    }

    private static async Task<HttpResponseMessage> NeverAnswer(HttpRequestMessage request, CancellationToken ct)
    {
        await Task.Delay(Timeout.Infinite, ct);
        throw new InvalidOperationException();
    }

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(HttpStatusCode status) =>
        (_, _) => Task.FromResult(new HttpResponseMessage(status));

    private static Task<Result<byte[]?>> RemoveAsync(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder,
        TimeSpan? timeout = null,
        CancellationToken? ct = null)
    {
        var client = new HttpClient(new FakeHttpMessageHandler(responder)) { BaseAddress = new Uri("http://imaging") };

        if (timeout is not null)
            client.Timeout = timeout.Value;

        return new HttpImageBackgroundRemover(client).RemoveAsync(Image, ct ?? Ct);
    }
}
