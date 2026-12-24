using System.Net;
using System.Text.Json;
using Vendora.BuildingBlocks.Results;

namespace Vendora.BuildingBlocks.Http;

public static class HttpErrorReader
{
    // Translates another service's error response into an Error. Never throws because of an unexpected body.
    public static async Task<Error> ReadErrorAsync(this HttpResponseMessage response, CancellationToken ct)
    {
        var status = (int)response.StatusCode;
        var type = response.StatusCode switch
        {
            HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity => ErrorType.Validation,
            HttpStatusCode.Unauthorized => ErrorType.Unauthorized,
            HttpStatusCode.Forbidden => ErrorType.Forbidden,
            HttpStatusCode.NotFound => ErrorType.NotFound,
            HttpStatusCode.Conflict => ErrorType.Conflict,
            _ => ErrorType.Unexpected
        };

        string? code = null, message = null;
        try
        {
            var text = await response.Content.ReadAsStringAsync(ct);
            if (!string.IsNullOrWhiteSpace(text))
            {
                using var document = JsonDocument.Parse(text);
                code = GetString(document.RootElement, "code");
                message = GetString(document.RootElement, "detail")
                          ?? GetString(document.RootElement, "message"); // Legacy ErrorResponse.
            }
        }
        catch (JsonException)
        {
            // Not JSON (proxy, HTML): the status code is enough to classify the error.
        }

        return new Error
        {
            Type = type,
            Code = code ?? ProblemCodes.FromStatus(status),
            Message = message ?? string.Empty
        };
    }

    private static string? GetString(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
        && !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()
            : null;
}
