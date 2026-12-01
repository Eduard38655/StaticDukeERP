using DukeERP.Domain.Common.Errors;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Common;

public static class ErrorResults
{
    public static IActionResult ToProblemResult(this Error error, HttpContext? httpContext = null)
    {
        ArgumentNullException.ThrowIfNull(error);

        var statusCode = error.Type switch
        {
            ErrorType.Validation => StatusCodes.Status400BadRequest,
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            ErrorType.Forbidden => StatusCodes.Status403Forbidden,
            ErrorType.Unavailable => StatusCodes.Status503ServiceUnavailable,
            _ => StatusCodes.Status500InternalServerError
        };

        var problem = new ProblemDetails
        {
            Detail = error.Description,
            Status = statusCode,
            Title = error.Code
        };
        if (httpContext is not null)
        {
            problem.Extensions["traceId"] = httpContext.TraceIdentifier;
        }
        return new ObjectResult(problem)
        {
            StatusCode = statusCode
        };
    }
}
