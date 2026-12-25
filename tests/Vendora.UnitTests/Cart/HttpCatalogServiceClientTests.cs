using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Vendora.BuildingBlocks.Results;
using Vendora.Services.Cart.Infrastructure.Clients;
using Vendora.TestSupport;

namespace Vendora.UnitTests.Cart;

public sealed class HttpCatalogServiceClientTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Tells_whether_the_variant_can_be_bought(bool isPurchasable)
    {
        var handler = Responding(new { productVariant = new { productId = 1, productVariantId = 7, sku = "A", isPurchasable } });

        var result = await CreateClient(handler).GetVariantAsync(7, TestContext.Current.CancellationToken);

        Assert.Equal(isPurchasable, result.Value.IsPurchasable);
    }

    [Fact]
    public async Task Response_without_is_purchasable_is_an_error()
    {
        var handler = Responding(new { productVariant = new { productId = 1, productVariantId = 7, sku = "A" } });

        var exception = await Assert.ThrowsAsync<JsonException>(
            () => CreateClient(handler).GetVariantAsync(7, TestContext.Current.CancellationToken));

        Assert.Contains("isPurchasable", exception.Message);
    }

    [Fact]
    public async Task Error_of_the_catalog_service_is_passed_on()
    {
        var handler = new FakeHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)
        {
            Content = JsonContent.Create(new { status = 404, code = "getting_product_variant.not_found" })
        }));

        var result = await CreateClient(handler).GetVariantAsync(7, TestContext.Current.CancellationToken);

        Assert.Equal(ErrorType.NotFound, result.Error.Type);
        Assert.Equal("getting_product_variant.not_found", result.Error.Code);
        Assert.Equal("/api/products/variants/7", Assert.Single(handler.RequestUris)!.AbsolutePath);
    }

    [Fact]
    public async Task Slow_catalog_service_does_not_hang_the_request()
    {
        var handler = new FakeHttpMessageHandler(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        var client = CreateClient(handler, TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => client.GetVariantAsync(7, TestContext.Current.CancellationToken));
    }

    private static FakeHttpMessageHandler Responding(object body) =>
        new((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(body) }));

    private static HttpCatalogServiceClient CreateClient(HttpMessageHandler handler, TimeSpan? timeout = null) =>
        new(new HttpClient(handler)
        {
            BaseAddress = new Uri("http://catalog"),
            Timeout = timeout ?? TimeSpan.FromSeconds(5)
        });
}
