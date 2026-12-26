using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Vendora.BuildingBlocks.Results;

namespace Vendora.BuildingBlocks.Http;

public static class ErrorHttpExtensions
{
    public static IResult ToHttpResult(this Error error) => TypedResults.Problem(error.ToProblemDetails());

    public static ProblemDetails ToProblemDetails(this Error error)
    {
        var status = error.Type.ToStatusCode();

        // The framework fills in title and type from the status.
        var problem = error.FieldErrors is { Count: > 0 } fields
            ? new HttpValidationProblemDetails(fields.ToDictionary())
            : new ProblemDetails();

        problem.Status = status;

        // The message of a 5xx error is internal and must not leave the service.
        problem.Detail = status switch
        {
            StatusCodes.Status503ServiceUnavailable => "The service is temporarily unavailable. Try again later.",
            >= 500 => "An unexpected error occurred.",
            _ => string.IsNullOrWhiteSpace(error.Message) ? null : error.Message
        };

        problem.Extensions[ProblemCodes.Extension] = string.IsNullOrWhiteSpace(error.Code)
            ? ProblemCodes.FromStatus(status)
            : error.Code;

        return problem;
    }

    public static int ToStatusCode(this ErrorType type) => type switch
    {
        ErrorType.Validation => StatusCodes.Status400BadRequest,
        ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorType.Forbidden => StatusCodes.Status403Forbidden,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        ErrorType.Unavailable => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status500InternalServerError
    };
}
