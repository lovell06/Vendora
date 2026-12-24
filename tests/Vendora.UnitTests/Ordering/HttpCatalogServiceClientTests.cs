using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Vendora.Services.Ordering.Infrastructure.Clients;
using Vendora.TestSupport;

namespace Vendora.UnitTests.Ordering;

public sealed class HttpCatalogServiceClientTests
{
    [Fact]
    public async Task Variant_that_cannot_be_bought_is_read_as_such()
    {
        var client = CreateClient(new
        {
            productId = 1, variantId = 7, productName = "Phone", variantName = "Black", sku = "A",
            price = 100, currency = "VND", isPurchasable = false
        });

        var result = await client.GetProductVariantsInfoAsync([7], TestContext.Current.CancellationToken);

        Assert.False(Assert.Single(result.Value.ProductVariants).IsPurchasable);
    }

    [Fact]
    public async Task Response_without_is_purchasable_is_an_error()
    {
        var client = CreateClient(new
        {
            productId = 1, variantId = 7, productName = "Phone", variantName = "Black", sku = "A",
            price = 100, currency = "VND"
        });

        var exception = await Assert.ThrowsAsync<JsonException>(
            () => client.GetProductVariantsInfoAsync([7], TestContext.Current.CancellationToken));

        Assert.Contains("isPurchasable", exception.Message);
    }

    private static HttpCatalogServiceClient CreateClient(object variant) =>
        new(new HttpClient(new FakeHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new { productVariants = new[] { variant } })
        })))
        {
            BaseAddress = new Uri("http://catalog")
        });
}
