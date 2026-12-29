using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Microsoft.JSInterop;
using NSubstitute;
using Vendora.TestSupport;
using Vendora.Web.Gateway;

namespace Vendora.UnitTests.Web;

public sealed class OrderPlacementTests
{
    private static readonly OrderInput Order = new([7], Guid.NewGuid(), "Cod", 130_000m, null);

    private readonly FakeTimeProvider _clock = new();
    private readonly List<string> _keys = [];

    [Fact]
    public async Task A_lost_answer_is_asked_for_again_with_the_same_key()
    {
        var placement = await CreateAsync(LostAnswer, Placed);

        var result = await PlaceAsync(placement);

        Assert.Equal(42, result.Value!.OrderId);
        Assert.False(placement.OutcomeUnknown);
        Assert.Equal(2, _keys.Count);
        Assert.Single(_keys.Distinct());
    }

    [Fact]
    public async Task After_three_lost_answers_the_customer_can_try_again_with_the_same_key()
    {
        var placement = await CreateAsync(LostAnswer, LostAnswer, LostAnswer, Placed);

        var lost = await PlaceAsync(placement);

        Assert.False(lost.Ok);
        Assert.True(placement.OutcomeUnknown);
        Assert.Equal(3, _keys.Count);

        var placed = await PlaceAsync(placement);

        Assert.True(placed.Ok);
        Assert.False(placement.OutcomeUnknown);
        Assert.Single(_keys.Distinct());
    }

    [Theory]
    [InlineData(HttpStatusCode.Conflict, "placing_order.price_changed")]
    [InlineData(HttpStatusCode.BadRequest, "inventory_item.insufficient_available_stock")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "placing_order.service_unavailable")]
    public async Task A_refusal_is_not_repeated_and_the_next_order_has_a_new_key(HttpStatusCode status, string code)
    {
        var placement = await CreateAsync(() => Refused(status, code), Placed);

        var refused = await PlaceAsync(placement);

        Assert.Equal(code, refused.Code);
        Assert.False(placement.OutcomeUnknown);
        Assert.Single(_keys);

        await PlaceAsync(placement);

        Assert.Equal(2, _keys.Distinct().Count());
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "server.unexpected_error")]
    [InlineData(HttpStatusCode.BadGateway, "gateway.upstream_unavailable")]
    [InlineData(HttpStatusCode.GatewayTimeout, "gateway.upstream_unavailable")]
    public async Task An_error_on_the_way_does_not_say_that_the_order_was_refused(HttpStatusCode status, string code)
    {
        var placement = await CreateAsync(() => Refused(status, code), Placed);

        Assert.True((await PlaceAsync(placement)).Ok);
        Assert.Single(_keys.Distinct());
    }

    [Fact]
    public async Task An_answer_that_cannot_be_read_counts_as_lost()
    {
        var placement = await CreateAsync(() => new HttpResponseMessage(HttpStatusCode.Created) { Content = JsonContent.Create<object?>(null) }, Placed);

        Assert.True((await PlaceAsync(placement)).Ok);
        Assert.Single(_keys.Distinct());
    }

    private static HttpResponseMessage LostAnswer() => throw new HttpRequestException("Connection reset");

    private static HttpResponseMessage Placed() => new(HttpStatusCode.Created)
    {
        Content = JsonContent.Create(new { orderId = 42, status = "Confirmed", total = 130_000m, paymentMethod = "Cod" })
    };

    private static HttpResponseMessage Refused(HttpStatusCode status, string code) => new(status)
    {
        Content = JsonContent.Create(new { code, detail = "No." })
    };

    private async Task<ApiResult<PlacedOrderDto>> PlaceAsync(OrderPlacement placement)
    {
        var placing = placement.PlaceAsync(Order);
        while (!placing.IsCompleted)
        {
            _clock.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(1, TestContext.Current.CancellationToken);
        }
        return await placing;
    }

    private async Task<OrderPlacement> CreateAsync(params Func<HttpResponseMessage>[] answers)
    {
        var handler = new FakeHttpMessageHandler((request, _) =>
        {
            _keys.Add(request.Headers.GetValues("Idempotency-Key").Single());
            return Task.FromResult(answers[_keys.Count - 1]());
        });
        var session = new UserSession(new ProtectedSessionStorage(Substitute.For<IJSRuntime>(), new EphemeralDataProtectionProvider()));
        await session.SignInAsync(new LoginResponse(Guid.NewGuid(), "token", new RefreshTokenDto(Guid.NewGuid(), "refresh")));
        var http = new HttpClient(handler) { BaseAddress = new Uri("http://gateway") };
        return new OrderPlacement(new GatewayClient(new GatewayTransport(http, session, NullLogger<GatewayTransport>.Instance), session), _clock);
    }
}
