using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using NSubstitute;
using Vendora.BuildingBlocks.Results;
using Vendora.Services.Ordering.Application.Abstractions.Authentication;
using Vendora.Services.Ordering.Infrastructure.Clients;
using Vendora.TestSupport;

namespace Vendora.UnitTests.Ordering;

public sealed class HttpIdentityServiceClientTests
{
    private static readonly Guid AddressId = Guid.NewGuid();

    private HttpRequestMessage? _request;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Address_is_asked_for_with_the_token_of_the_customer()
    {
        var client = CreateClient(HttpStatusCode.OK, new
        {
            id = AddressId, recipientName = "Lan", phoneNumber = "0901234567", province = "Đà Nẵng",
            district = (string?)null, ward = "Hải Châu", street = "2 Bạch Đằng", note = "Gọi trước", isDefault = true
        });

        var address = (await client.GetAddressAsync(AddressId, Ct)).Value;

        Assert.Equal(("Lan", "0901234567", "Đà Nẵng"), (address.RecipientName, address.PhoneNumber, address.Province));
        Assert.Equal((null, "Hải Châu", "2 Bạch Đằng", "Gọi trước"), (address.District, address.Ward, address.Street, address.Note));
        Assert.Equal($"/api/users/me/addresses/{AddressId}", _request!.RequestUri!.AbsolutePath);
        Assert.Equal("bearer customer-token", _request.Headers.Authorization!.ToString());
    }

    [Fact]
    public async Task Unknown_address_keeps_the_error_of_identity()
    {
        var client = CreateClient(HttpStatusCode.NotFound, new { status = 404, code = "address.not_found" });

        var error = (await client.GetAddressAsync(AddressId, Ct)).Error;

        Assert.Equal((ErrorType.NotFound, "address.not_found"), (error.Type, error.Code));
    }

    [Fact]
    public async Task Address_without_a_required_field_is_an_error()
    {
        var client = CreateClient(HttpStatusCode.OK, new { id = AddressId, recipientName = "Lan" });

        await Assert.ThrowsAsync<JsonException>(() => client.GetAddressAsync(AddressId, Ct));
    }

    private HttpIdentityServiceClient CreateClient(HttpStatusCode status, object body)
    {
        var user = Substitute.For<ICurrentUser>();
        user.GetAccessTokenAsync().Returns("customer-token");

        var handler = new FakeHttpMessageHandler((request, _) =>
        {
            _request = request;
            return Task.FromResult(new HttpResponseMessage(status) { Content = JsonContent.Create(body) });
        });

        return new HttpIdentityServiceClient(new HttpClient(handler) { BaseAddress = new Uri("http://identity") }, user);
    }
}
