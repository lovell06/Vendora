using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Vendora.Services.Catalog.Infrastructure.Clients;
using Vendora.TestSupport;

namespace Vendora.UnitTests.Catalog;

public sealed class HttpInventoryClientTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(0, 0)]
    [InlineData(100, 1)]
    [InlineData(101, 2)]
    public async Task Asks_for_up_to_one_hundred_variants_at_a_time(int variants, int requests)
    {
        // Answers with ten times the ID of every variant it is asked about.
        var handler = new FakeHttpMessageHandler(async (request, ct) =>
        {
            var body = await request.Content!.ReadFromJsonAsync<JsonElement>(ct);
            var ids = body.GetProperty("productVariantIds").EnumerateArray().Select(id => id.GetInt64()).ToList();
            Assert.InRange(ids.Count, 1, 100);
            return Json(new { variants = ids.Select(id => new { productVariantId = id, availableQuantity = id * 10 }) });
        });

        var result = await CreateClient(handler)
            .ListAvailabilityAsync([.. Enumerable.Range(1, variants).Select(id => (long)id)], Ct);

        Assert.Equal(variants, result.Value.Count);
        Assert.All(result.Value, pair => Assert.Equal(pair.Key * 10, pair.Value));
        Assert.Equal(requests, handler.RequestUris.Count);
        Assert.All(handler.RequestUris, uri => Assert.Equal("/internal/availability", uri!.AbsolutePath));
    }

    [Fact]
    public async Task Response_without_quantity_is_an_error()
    {
        var handler = new FakeHttpMessageHandler((_, _) =>
            Task.FromResult(Json(new { variants = new[] { new { productVariantId = 1 } } })));

        var exception = await Assert.ThrowsAsync<JsonException>(
            () => CreateClient(handler).ListAvailabilityAsync([1], Ct));

        Assert.Contains("availableQuantity", exception.Message);
    }

    [Fact]
    public async Task Error_of_inventory_is_passed_on()
    {
        var handler = new FakeHttpMessageHandler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = JsonContent.Create(new { code = "some.code" }) }));

        var result = await CreateClient(handler).ListAvailabilityAsync([1], Ct);

        Assert.Equal("some.code", result.Error.Code);
    }

    private static HttpResponseMessage Json(object body) =>
        new(HttpStatusCode.OK) { Content = JsonContent.Create(body) };

    private static HttpInventoryClient CreateClient(HttpMessageHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("http://inventory") });
}
