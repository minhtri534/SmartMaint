using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using SmartMaint.Api.Common.Errors;
using SmartMaint.Api.Common.Security;

namespace SmartMaint.Api.Common.Extensions;

/// <summary>How many calls a minute are allowed. Bound from the "RateLimits" config section.</summary>
public sealed class RateLimitOptions
{
    public const string SectionName = "RateLimits";
    public const string LoginPolicy = "login";
    public const string AiPolicy = "ai";

    /// <summary>
    /// Sign-ins from one address. A classroom or an office shares one address, so this is far above what a whole room
    /// needs at once and only stops a script that tries passwords.
    /// </summary>
    public int LoginPerMinute { get; init; } = 30;

    /// <summary>Questions to the AI from one account: every one is a paid call.</summary>
    public int AiPerMinute { get; init; } = 20;

    /// <summary>
    /// The header in which the proxy in front of the API writes the caller's address. Empty = no proxy: the address of the
    /// connection itself is used. On Railway it is filled in without any setting.
    /// </summary>
    public string? ClientIpHeader { get; init; }
}

/// <summary>
/// BR-6: limits on signing in (per client address) and on the AI (per account), with ASP.NET Core's own rate limiter.
/// The counters live in memory, which is enough for the one API instance we run.
/// </summary>
internal static class RateLimitExtensions
{
    /// <summary>
    /// Railway's edge writes the caller's address in X-Real-IP itself, replacing what the client sent. X-Forwarded-For is
    /// not used: a client can put any address at the front of that list.
    /// </summary>
    private const string RailwayClientIpHeader = "X-Real-IP";

    public static IServiceCollection AddRateLimits(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<RateLimitOptions>().Bind(configuration.GetSection(RateLimitOptions.SectionName));

        var header = configuration[$"{RateLimitOptions.SectionName}:{nameof(RateLimitOptions.ClientIpHeader)}"];
        if (string.IsNullOrWhiteSpace(header) && !string.IsNullOrEmpty(configuration["RAILWAY_PROJECT_ID"]))
        {
            header = RailwayClientIpHeader; // Railway sets RAILWAY_PROJECT_ID on every service it runs
        }

        services.Configure<ForwardedHeadersOptions>(options =>
        {
            // Without a known proxy nobody may tell us their address: the header would be the client's own claim.
            options.ForwardedHeaders = string.IsNullOrWhiteSpace(header) ? ForwardedHeaders.None : ForwardedHeaders.XForwardedFor;
            if (!string.IsNullOrWhiteSpace(header)) options.ForwardedForHeaderName = header;
            options.ForwardLimit = 1; // the last value only: the one our own proxy wrote
            // The proxy's internal address changes and the API is only reachable through it.
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
        });

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(RateLimitOptions.LoginPolicy, context =>
                PerMinute(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", Limits(context).LoginPerMinute));
            options.AddPolicy(RateLimitOptions.AiPolicy, context =>
                PerMinute(context.User.FindFirst(AppClaims.UserId)?.Value ?? "signed out", Limits(context).AiPerMinute));
            options.OnRejected = (rejected, _) => new ValueTask(WriteTooManyAsync(rejected));
        });
        return services;
    }

    private static RateLimitOptions Limits(HttpContext context) =>
        context.RequestServices.GetRequiredService<IOptions<RateLimitOptions>>().Value;

    private static RateLimitPartition<string> PerMinute(string key, int limit) =>
        RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = limit,
            Window = TimeSpan.FromMinutes(1),
        });

    private static Task WriteTooManyAsync(OnRejectedContext rejected)
    {
        var wait = rejected.Lease.TryGetMetadata(MetadataName.RetryAfter, out var after) ? after : TimeSpan.FromMinutes(1);
        var seconds = Math.Max(1, (int)Math.Ceiling(wait.TotalSeconds));
        rejected.HttpContext.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
        return ProblemFactory.WriteAsync(
            rejected.HttpContext, StatusCodes.Status429TooManyRequests, "request.too_many",
            $"Too many tries in a short time. Wait {seconds} second{(seconds == 1 ? string.Empty : "s")} and try again.");
    }
}
