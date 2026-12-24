using System.Diagnostics;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Vendora.BuildingBlocks.Http;

public static class AuthorizationLogging
{
    public static IServiceCollection AddAuthorizationLogging(this IServiceCollection services) =>
        services.AddSingleton<IAuthorizationMiddlewareResultHandler, LoggingAuthorizationResultHandler>();
}

internal sealed class LoggingAuthorizationResultHandler(ILogger<LoggingAuthorizationResultHandler> logger)
    : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _defaultHandler = new();

    public async Task HandleAsync(
        RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        if (authorizeResult.Forbidden)
        {
            logger.LogWarning("User {UserId} is not allowed to {Method} {Path} (TraceId {TraceId})",
                context.User.Identity?.Name, context.Request.Method, context.Request.Path, TraceId(context));
        }
        // A request without a token is not logged. The Gateway already refuses invalid tokens,
        // so one that gets here usually means that the Jwt settings of the two differ.
        else if (authorizeResult.Challenged
                 && (await context.AuthenticateAsync()).Failure is { } failure)
        {
            logger.LogWarning("Access token refused on {Method} {Path}: {Reason} (TraceId {TraceId})",
                context.Request.Method, context.Request.Path, failure.Message, TraceId(context));
        }

        await _defaultHandler.HandleAsync(next, context, policy, authorizeResult);
    }

    private static string TraceId(HttpContext context) => Activity.Current?.Id ?? context.TraceIdentifier;
}
