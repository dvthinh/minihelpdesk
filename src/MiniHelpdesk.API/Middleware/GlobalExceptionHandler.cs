using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using MiniHelpdesk.Domain.Exceptions;

namespace MiniHelpdesk.API.Middleware;

public class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var traceId = httpContext.TraceIdentifier;

        if (exception is ValidationException validationException)
        {
            var problem = new ValidationProblemDetails(
                validationException.Errors.ToDictionary(kvp => kvp.Key, kvp => kvp.Value))
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Validation Failed",
                Detail = validationException.Message,
                Instance = httpContext.Request.Path
            };
            problem.Extensions["traceId"] = traceId;

            httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
            await httpContext.Response.WriteAsJsonAsync(problem, cancellationToken);
            return true;
        }

        var (statusCode, title, detail) = exception switch
        {
            UnauthorizedException ex => (StatusCodes.Status401Unauthorized, "Unauthorized", ex.Message),
            ForbiddenException ex => (StatusCodes.Status403Forbidden, "Forbidden", ex.Message),
            NotFoundException ex => (StatusCodes.Status404NotFound, "Not Found", ex.Message),
            ConflictException ex => (StatusCodes.Status409Conflict, "Conflict", ex.Message),
            SqlException sqlEx => MapSqlException(sqlEx),
            _ => (StatusCodes.Status500InternalServerError, "Internal Server Error", "An unexpected error occurred while processing your request.")
        };

        if (statusCode >= 500)
        {
            logger.LogError(exception, "Unhandled exception on {Method} {Path} (TraceId: {TraceId})",
                httpContext.Request.Method, httpContext.Request.Path, traceId);
        }
        else
        {
            logger.LogWarning("Request failed with {StatusCode} on {Method} {Path} (TraceId: {TraceId}): {Title}",
                statusCode, httpContext.Request.Method, httpContext.Request.Path, traceId, title);
        }

        var details = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = httpContext.Request.Path
        };
        details.Extensions["traceId"] = traceId;

        httpContext.Response.StatusCode = statusCode;
        await httpContext.Response.WriteAsJsonAsync(details, cancellationToken);
        return true;
    }

    private static (int StatusCode, string Title, string Detail) MapSqlException(SqlException ex)
    {
        return ex.Number switch
        {
            50001 or 50002 or 50003 or 50005 => (StatusCodes.Status400BadRequest, "Bad Request", ex.Message),
            50004 => (StatusCodes.Status404NotFound, "Not Found", "The requested resource was not found."),
            2601 or 2627 => (StatusCodes.Status409Conflict, "Conflict", "A record with the same unique value already exists."),
            547 => (StatusCodes.Status409Conflict, "Conflict", "This operation violates a data relationship constraint."),
            _ => (StatusCodes.Status500InternalServerError, "Database Error", "A database error occurred while processing your request.")
        };
    }
}
