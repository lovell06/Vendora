using Vendora.BuildingBlocks.Http;

namespace Vendora.Services.Ordering.Infrastructure.Clients;

internal static class ServiceHttp
{
    public static async Task<Result<T>> SendForJsonAsync<T>(
        this HttpClient client, HttpRequestMessage request, string service, CancellationToken ct)
    {
        var result = await client.SendToServiceAsync(request, service, ct);
        if (result.IsFailure)
            return Result<T>.Failure(result.Error);

        using var response = result.Value;
        if (!response.IsSuccessStatusCode)
            return Result<T>.Failure(await response.ReadErrorAsync(ct));

        var content = await response.Content.ReadFromJsonAsync<T>(ct)
                      ?? throw new InvalidOperationException($"Cannot convert JSON from {service}.");
        return Result<T>.Success(content);
    }

    public static async Task<Result<HttpResponseMessage>> SendToServiceAsync(
        this HttpClient client, HttpRequestMessage request, string service, CancellationToken ct)
    {
        try
        {
            var response = await client.SendAsync(request, ct);
            var status = (int)response.StatusCode;
            if (status < 500)
                return Result<HttpResponseMessage>.Success(response);

            response.Dispose();
            return Result<HttpResponseMessage>.Failure(Unavailable($"{service} answered {status}."));
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            return Result<HttpResponseMessage>.Failure(Unavailable($"Could not reach {service}."));
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return Result<HttpResponseMessage>.Failure(
                Unavailable($"{service} did not answer within {client.Timeout.TotalSeconds} seconds."));
        }
    }

    public static Error Unavailable(string reason) => Error.Unavailable("placing_order.service_unavailable", reason);
}
