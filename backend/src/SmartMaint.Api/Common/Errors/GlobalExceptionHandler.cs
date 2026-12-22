using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SmartMaint.Api.Common.Security;

namespace SmartMaint.Api.Common.Errors;

/// <summary>
/// Turns exceptions into ProblemDetails. Controllers and services never build error responses themselves:
/// services throw <see cref="AppException"/>, validators throw <see cref="ValidationException"/>; a unique index hit by a
/// race answers 409 here.
/// </summary>
internal sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        switch (exception)
        {
            case AppException app:
                await ProblemFactory.WriteAsync(context, ToStatus(app.Kind), app.Code, app.Message);
                return true;

            case ValidationException validation:
            {
                var problem = ProblemFactory.Create(
                    context, StatusCodes.Status400BadRequest, "validation.failed", "One or more fields are invalid.");
                problem.Extensions[ProblemFactory.ErrorsKey] = validation.Errors
                    .GroupBy(e => ToCamelCase(e.PropertyName))
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(problem, options: null, "application/problem+json", cancellationToken);
                return true;
            }

            // Two requests changed the same record at the same moment (IVersioned): the first one is kept.
            case DbUpdateConcurrencyException:
                await ProblemFactory.WriteAsync(context, StatusCodes.Status409Conflict, ConcurrencyErrors.ChangedCode,
                    ConcurrencyErrors.ChangedMessage);
                return true;

            // Two requests saved the same thing at the same moment (two ratings, two "not fixed" reports...): the service
            // checked first, the database's unique index decided.
            case DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } }:
                await ProblemFactory.WriteAsync(context, StatusCodes.Status409Conflict, "data.already_saved",
                    "Someone saved the same thing at the same moment. Reload the page and try again.");
                return true;

            default:
                // The user sees only the reference; the log line says who met the error, where, and what it was.
                var reference = ProblemFactory.NewReference();
                logger.LogError(
                    exception, "Unhandled exception, reference {Reference}, trace {TraceId}: {Method} {Path}, user {UserId} ({Role})",
                    reference, context.TraceIdentifier, context.Request.Method, context.Request.Path,
                    context.User.FindFirst(AppClaims.UserId)?.Value ?? "none", context.User.FindFirst(AppClaims.Role)?.Value ?? "signed out");
                await ProblemFactory.WriteUnexpectedAsync(context, reference);
                return true;
        }
    }

    private static int ToStatus(ErrorKind kind) => kind switch
    {
        ErrorKind.BadRequest => StatusCodes.Status400BadRequest,
        ErrorKind.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorKind.Forbidden => StatusCodes.Status403Forbidden,
        ErrorKind.NotFound => StatusCodes.Status404NotFound,
        ErrorKind.Conflict => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status500InternalServerError,
    };

    private static string ToCamelCase(string name) =>
        string.IsNullOrEmpty(name) ? name : char.ToLowerInvariant(name[0]) + name[1..];
}
