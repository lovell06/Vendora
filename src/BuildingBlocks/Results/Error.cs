namespace Vendora.BuildingBlocks.Results;

public class Error
{
    public string Code { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public ErrorType Type { get; init; }
    public IReadOnlyDictionary<string, string[]>? FieldErrors { get; init; }

    public override string ToString()
    {
        return $"{Type}: {Code}. {Message}";
    }

    public static Error Unexpected(string code, string message) => new()
    {
        Code = code,
        Message = message,
        Type = ErrorType.Unexpected
    };

    public static Error Validation(string code, string message) => new()
    {
        Code = code,
        Message = message,
        Type = ErrorType.Validation
    };

    public static Error NotFound(string code, string message) => new()
    {
        Code = code,
        Message = message,
        Type = ErrorType.NotFound
    };

    public static Error Conflict(string code, string message) => new()
    {
        Code = code,
        Message = message,
        Type = ErrorType.Conflict
    };

    public static Error Unauthorized(string code = "", string message = "") => new()
    {
        Code = code,
        Message = message,
        Type = ErrorType.Unauthorized
    };

    public static Error Forbidden(string code = "", string message = "") => new()
    {
        Code = code,
        Message = message,
        Type = ErrorType.Forbidden
    };

    public static Error Unavailable(string code, string message) => new()
    {
        Code = code,
        Message = message,
        Type = ErrorType.Unavailable
    };
}