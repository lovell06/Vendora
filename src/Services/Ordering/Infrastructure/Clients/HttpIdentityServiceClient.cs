namespace Vendora.Services.Ordering.Infrastructure.Clients;

public sealed class HttpIdentityServiceClient(HttpClient client, ICurrentUser user) : IIdentityServiceClient
{
    public async Task<Result<AddressDto>> GetAddressAsync(Guid addressId, CancellationToken ct)
    {
        using var message = new HttpRequestMessage(HttpMethod.Get, $"/api/users/me/addresses/{addressId}");
        message.Headers.Authorization = new AuthenticationHeaderValue(
            scheme: "bearer",
            parameter: await user.GetAccessTokenAsync());

        return await client.SendForJsonAsync<AddressDto>(message, "Identity", ct);
    }
}
