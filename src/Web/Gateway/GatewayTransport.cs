using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Vendora.Web.Gateway;

// HTTP plumbing shared by GatewayClient (storefront) and AdminGatewayClient (back office).
public sealed class GatewayTransport(HttpClient http, UserSession session, ILogger<GatewayTransport> logger)
{
    public Task<ApiResult<T>> SendAsync<T>(
        HttpMethod method, string url, object? body = null, bool auth = false, string? idempotencyKey = null,
        CancellationToken ct = default) =>
        SendCoreAsync<T>(method, url, body is null ? null : JsonContent.Create(body), auth, ct, idempotencyKey: idempotencyKey);

    public Task<ApiResult<T>> SendFormAsync<T>(
        HttpMethod method, string url, HttpContent form, bool auth = true, CancellationToken ct = default) =>
        SendCoreAsync<T>(method, url, form, auth, ct);

    public Task<ApiResult<byte[]>> SendFormForBytesAsync(
        HttpMethod method, string url, HttpContent form, CancellationToken ct = default) =>
        SendCoreAsync<byte[]>(method, url, form, true, ct, (content, token) => content.ReadAsByteArrayAsync(token));

    private async Task<ApiResult<T>> SendCoreAsync<T>(
        HttpMethod method, string url, HttpContent? content, bool auth, CancellationToken ct,
        Func<HttpContent, CancellationToken, Task<T>>? read = null, string? idempotencyKey = null)
    {
        try
        {
            using var request = new HttpRequestMessage(method, url) { Content = content };
            if (auth)
            {
                await session.EnsureLoadedAsync();
                if (!session.IsAuthenticated)
                    return ApiResult<T>.Fail(Vendora.Web.Localization.Text.Get("Please sign in to continue."), HttpStatusCode.Unauthorized);
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.Current!.AccessToken);
            }

            if (idempotencyKey is not null) request.Headers.Add("Idempotency-Key", idempotencyKey);

            using var response = await http.SendAsync(request, ct);

            if (response.IsSuccessStatusCode)
            {
                if (typeof(T) == typeof(NoContent))
                    return ApiResult<T>.Success(default!, response.StatusCode);

                var value = read is null
                    ? await response.Content.ReadFromJsonAsync<T>(ct)
                    : await read(response.Content, ct);
                return value is null
                    ? ApiResult<T>.Fail(Vendora.Web.Localization.Text.Get("The server returned an empty response."), response.StatusCode)
                    : ApiResult<T>.Success(value, response.StatusCode);
            }

            if (auth && response.StatusCode == HttpStatusCode.Unauthorized)
                await session.SignOutAsync(); // The backend has no refresh endpoint; an expired token ends the session.

            var (message, code, traceId) = await ReadErrorAsync(response, ct);

            // The query is left out: it may hold what a customer typed.
            if ((int)response.StatusCode >= 500)
                logger.LogError("Gateway returned {StatusCode} {ErrorCode} for {Method} {Path} (TraceId {TraceId})",
                    (int)response.StatusCode, code, method, PathOf(url), traceId);

            return ApiResult<T>.Fail(message, response.StatusCode, code) with { TraceId = traceId };
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "Gateway returned a body that could not be read for {Method} {Path}", method, PathOf(url));
            return ApiResult<T>.Fail(Vendora.Web.Localization.Text.Get("Unexpected response from the server."), HttpStatusCode.BadGateway);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            if (ct.IsCancellationRequested) throw;
            logger.LogError(ex, "Gateway could not be reached for {Method} {Path}", method, PathOf(url));
            return ApiResult<T>.Fail(Vendora.Web.Localization.Text.Get("Unable to connect. Check your connection and try again."), HttpStatusCode.ServiceUnavailable);
        }
    }

    private static string PathOf(string url) => url.Split('?')[0];

    // Backend errors are ProblemDetails (RFC 9457).
    private static async Task<(string Message, string? Code, string? TraceId)> ReadErrorAsync(
        HttpResponseMessage response, CancellationToken ct)
    {
        string? code = null, detail = null, traceId = null;
        try
        {
            var text = await response.Content.ReadAsStringAsync(ct);
            if (!string.IsNullOrWhiteSpace(text))
            {
                using var doc = JsonDocument.Parse(text);
                code = GetString(doc.RootElement, "code");
                traceId = GetString(doc.RootElement, "traceId");
                detail = GetString(doc.RootElement, "detail");
            }
        }
        catch (JsonException) { }

        // 5xx details are only a generic English sentence, so use the translated text below instead.
        if (detail is not null && (int)response.StatusCode < 500)
            return (Vendora.Web.Localization.Text.Get(detail), code, traceId);

        return (Vendora.Web.Localization.Text.Get(response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "Please sign in to continue.",
            HttpStatusCode.Forbidden => "You do not have permission to do this.",
            HttpStatusCode.NotFound => "We could not find what you asked for.",
            HttpStatusCode.Conflict => "That conflicts with the current state. Please try again.",
            HttpStatusCode.RequestEntityTooLarge => "The upload is too large.",
            _ => "Unable to complete your request. Please try again later."
        }), code, traceId);
    }

    private static string? GetString(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
        && !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()
            : null;
}
