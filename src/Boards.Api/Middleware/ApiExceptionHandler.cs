using Boards.Api.Domain;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Boards.Api.Middleware;

/// <summary>Maps domain and concurrency exceptions to RFC 7807 Problem Details.</summary>
internal sealed class ApiExceptionHandler(IProblemDetailsService problemDetails, ILogger<ApiExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        // Domain messages are written by us and safe to return; anything else stays a generic 500.
        var (status, title, detail) = exception switch
        {
            NotFoundException e => (StatusCodes.Status404NotFound, "Not found", e.Message),
            ConcurrencyConflictException e => (StatusCodes.Status409Conflict, "Version conflict", e.Message),
            DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "Version conflict",
                "The card was modified by someone else. Reload the board and try again."),
            UserNotFoundException e => (StatusCodes.Status404NotFound, "Not found", e.Message),
            ForbiddenException e => (StatusCodes.Status403Forbidden, "Forbidden", e.Message),
            ConflictException e => (StatusCodes.Status409Conflict, "Conflict", e.Message),
            DomainException e => (StatusCodes.Status400BadRequest, "Invalid request", e.Message),
            // Malformed or incomplete JSON body (e.g. a missing required "version").
            BadHttpRequestException e => (e.StatusCode, "Invalid request", e.Message),
            _ => (0, null, null),
        };

        if (status == 0)
            return false;

        logger.LogInformation("Request rejected with {Status}: {Detail}", status, detail);

        httpContext.Response.StatusCode = status;
        var problem = new ProblemDetails { Status = status, Title = title, Detail = detail };
        if (exception is ConcurrencyConflictException conflict)
            problem.Extensions["currentVersion"] = conflict.ActualVersion;

        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });
    }
}
