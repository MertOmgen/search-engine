using Microsoft.AspNetCore.Mvc;
using SearchEngine.Domain.Common;

namespace SearchEngine.Api.Common;

/// <summary>
/// Converts Result Pattern responses into consistent HTTP results.
/// </summary>
public static class ResultExtensions
{
    /// <summary>Maps a result to an ASP.NET Core action result.</summary>
    public static ActionResult<T> ToActionResult<T>(this Result<T> result, ControllerBase controller)
    {
        if (result.IsSuccess)
        {
            return controller.Ok(result.Value);
        }

        var statusCode = result.Error.Type switch
        {
            ErrorType.Validation => StatusCodes.Status400BadRequest,
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.RateLimited => StatusCodes.Status429TooManyRequests,
            ErrorType.ProviderUnavailable => StatusCodes.Status503ServiceUnavailable,
            ErrorType.AiProviderFailure => StatusCodes.Status503ServiceUnavailable,
            _ => StatusCodes.Status500InternalServerError
        };

        return controller.StatusCode(statusCode, ToProblem(result.Error, statusCode));
    }

    private static ProblemDetails ToProblem(Error error, int statusCode)
    {
        return new ProblemDetails
        {
            Title = error.Code,
            Detail = error.Message,
            Status = statusCode
        };
    }
}
