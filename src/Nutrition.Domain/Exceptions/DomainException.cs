namespace Nutrition.Domain.Exceptions;

public class DomainException : Exception
{
    public string ErrorCode { get; }
    public int StatusCode { get; }
    public IDictionary<string, string[]>? ValidationErrors { get; }

    public DomainException(
        string errorCode,
        string message,
        int statusCode = 400,
        IDictionary<string, string[]>? validationErrors = null)
        : base(message)
    {
        ErrorCode = errorCode;
        StatusCode = statusCode;
        ValidationErrors = validationErrors;
    }

    public static DomainException BadRequest(string errorCode, string message, IDictionary<string, string[]>? errors = null) =>
        new(errorCode, message, 400, errors);

    public static DomainException Unauthorized(string errorCode, string message) =>
        new(errorCode, message, 401);

    public static DomainException Forbidden(string errorCode, string message) =>
        new(errorCode, message, 403);

    public static DomainException NotFound(string errorCode, string message) =>
        new(errorCode, message, 404);

    public static DomainException Conflict(string errorCode, string message) =>
        new(errorCode, message, 409);
}
