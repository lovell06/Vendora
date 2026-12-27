using Vendora.BuildingBlocks.Http;

namespace Vendora.Services.Ordering.Infrastructure.Clients;

public sealed class HttpIdentityServiceClient(HttpClient client, ICurrentUser user) : IIdentityServiceClient
{
    public async Task<Result<AddressDto>> GetAddressAsync(Guid addressId, CancellationToken ct)
    {
        using var message = new HttpRequestMessage(HttpMethod.Get, $"/api/users/me/addresses/{addressId}");
        message.Headers.Authorization = new AuthenticationHeaderValue(
            scheme: "bearer",
            parameter: await user.GetAccessTokenAsync());

        using var response = await client.SendAsync(message, ct);

        if (!response.IsSuccessStatusCode)
            return Result<AddressDto>.Failure(await response.ReadErrorAsync(ct));

        var content = await response.Content.ReadFromJsonAsync<AddressDto>(ct)
                      ?? throw new InvalidOperationException("Cannot convert JSON from HTTP response.");

        return Result<AddressDto>.Success(content);
    }
}
