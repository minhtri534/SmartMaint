using Microsoft.AspNetCore.Mvc;

namespace SmartMaint.Api.Common.Errors;

/// <summary>
/// Every error response is RFC 7807 ProblemDetails with an extra "code" field ("module.reason").
/// Clients switch on "code", never on "title" / "detail" text.
/// </summary>
internal static class ProblemFactory
{
    public const string CodeKey = "code";
    public const string ErrorsKey = "errors";

    /// <summary>Only on a 500: the short code the user reads out to support; the log line of the error has the same one.</summary>
    public const string ReferenceKey = "reference";

    public static ProblemDetails Create(HttpContext context, int status, string code, string detail)
    {
        var problem = new ProblemDetails
        {
            Status = status,
            Title = ReasonPhrase(status),
            Detail = detail,
            Instance = context.Request.Path,
        };
        problem.Extensions[CodeKey] = code;
        problem.Extensions["traceId"] = context.TraceIdentifier;
        return problem;
    }

    public static Task WriteAsync(HttpContext context, int status, string code, string detail)
    {
        context.Response.StatusCode = status;
        return context.Response.WriteAsJsonAsync(
            Create(context, status, code, detail), options: null, contentType: "application/problem+json");
    }

    /// <summary>The answer to an error nobody expected: nothing about the error itself, only the code to find it in the log.</summary>
    public static Task WriteUnexpectedAsync(HttpContext context, string reference)
    {
        var problem = Create(context, StatusCodes.Status500InternalServerError, "server.error", "An unexpected error occurred.");
        problem.Extensions[ReferenceKey] = reference;
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        return context.Response.WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json");
    }

    /// <summary>8 characters, e.g. "7F3A09C1": short enough to say on the phone.</summary>
    public static string NewReference() => Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();

    private static string ReasonPhrase(int status) =>
        Microsoft.AspNetCore.WebUtilities.ReasonPhrases.GetReasonPhrase(status);
}
