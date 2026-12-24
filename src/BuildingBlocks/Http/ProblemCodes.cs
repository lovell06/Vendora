namespace Vendora.BuildingBlocks.Http;

public static class ProblemCodes
{
    public const string Extension = "code";
    public const string Unexpected = "server.unexpected_error";

    // For errors that do not originate from an Error (JwtBearer 401, unknown route 404, 415, YARP 502...).
    public static string FromStatus(int status) => status switch
    {
        400 => "request.invalid",
        401 => "auth.unauthenticated",
        403 => "auth.forbidden",
        404 => "request.not_found",
        405 => "request.method_not_allowed",
        413 => "request.payload_too_large",
        415 => "request.unsupported_media_type",
        502 or 503 or 504 => "gateway.upstream_unavailable",
        >= 500 => Unexpected,
        _ => $"http.{status}"
    };
}
