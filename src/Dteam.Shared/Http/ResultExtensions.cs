using Dteam.Shared.Results;
using Microsoft.AspNetCore.Http;

namespace Dteam.Shared.Http;

/// <summary>
/// HTTP mapping extensions for converting <see cref="Result"/> and <see cref="Error"/> instances into RFC 7807 ProblemDetails responses.
/// </summary>
public static class ResultExtensions
{
    /// <summary>
    /// Converts a failed <see cref="Result"/> into an <see cref="IResult"/> ProblemDetails response.
    /// </summary>
    /// <param name="result">The failed result.</param>
    /// <returns>An HTTP ProblemDetails <see cref="IResult"/>.</returns>
    /// <exception cref="InvalidOperationException">Thrown when <paramref name="result"/> is successful or has no error.</exception>
    public static IResult ToProblemDetails(this Result result)
    {
        if (result.IsSuccess || result.Error is null)
        {
            throw new InvalidOperationException("Cannot convert a successful Result to ProblemDetails.");
        }

        return result.Error.ToProblemDetails();
    }

    /// <summary>
    /// Converts an <see cref="Error"/> into an <see cref="IResult"/> ProblemDetails response.
    /// </summary>
    /// <param name="error">The error to map.</param>
    /// <returns>An HTTP ProblemDetails <see cref="IResult"/>.</returns>
    public static IResult ToProblemDetails(this Error error)
    {
        (int statusCode, string title) = error.Type switch
        {
            ErrorType.Validation => (StatusCodes.Status400BadRequest, "Bad Request"),
            ErrorType.Unauthorized => (StatusCodes.Status401Unauthorized, "Unauthorized"),
            ErrorType.Forbidden => (StatusCodes.Status403Forbidden, "Forbidden"),
            ErrorType.NotFound => (StatusCodes.Status404NotFound, "Not Found"),
            ErrorType.Conflict => (StatusCodes.Status409Conflict, "Conflict"),
            _ => (StatusCodes.Status500InternalServerError, "Internal Server Error"),
        };

        return TypedResults.Problem(
            statusCode: statusCode,
            title: title,
            detail: error.Description,
            extensions: new Dictionary<string, object?>
            {
                ["errorCode"] = error.Code,
            });
    }
}
