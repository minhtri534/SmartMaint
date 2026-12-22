using System.Net;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SmartMaint.Api.Common.Extensions;
using SmartMaint.Api.Common.Security;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Core;

/// <summary>BR-6: the real middleware (forwarded headers + rate limiter) in front of an endpoint that always answers 200.</summary>
public sealed class RateLimitTests
{
    private readonly record struct Answer(int Status, string Body, string? RetryAfter);

    private static Func<string, string, long?, string?, Task<Answer>> Api(params (string Key, string Value)[] settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.ToDictionary(s => s.Key, s => (string?)s.Value)).Build();
        var services = new ServiceCollection().AddLogging().AddRateLimits(configuration).BuildServiceProvider();
        var app = new ApplicationBuilder(services);
        app.UseForwardedHeaders();
        app.UseRateLimiter();
        app.Run(context =>
        {
            context.Response.StatusCode = StatusCodes.Status200OK;
            return Task.CompletedTask;
        });
        var pipeline = app.Build();

        return async (policy, connectionIp, accountId, realIp) =>
        {
            using var body = new MemoryStream();
            var context = new DefaultHttpContext { RequestServices = services };
            context.Response.Body = body;
            context.Connection.RemoteIpAddress = IPAddress.Parse(connectionIp);
            if (realIp is not null) context.Request.Headers["X-Real-IP"] = realIp;
            context.Request.Headers["X-Forwarded-For"] = $"{Guid.NewGuid():N}"; // a client's own claim: never used
            if (accountId is { } id) context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(AppClaims.UserId, $"{id}")], "test"));
            context.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(new EnableRateLimitingAttribute(policy)), policy));
            await pipeline(context);
            return new Answer(context.Response.StatusCode, System.Text.Encoding.UTF8.GetString(body.ToArray()), context.Response.Headers.RetryAfter);
        };
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Login_AClassroomOf12AccountsWithATypoEach_IsNotLimited()
    {
        var call = Api();

        for (var i = 0; i < 24; i++) Assert.Equal(200, (await call(RateLimitOptions.LoginPolicy, "203.0.113.7", null, null)).Status);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Login_OverTheLimit_Answers429WithAClearMessage()
    {
        var call = Api(("RateLimits:LoginPerMinute", "2"));
        await call(RateLimitOptions.LoginPolicy, "203.0.113.7", null, null);
        await call(RateLimitOptions.LoginPolicy, "203.0.113.7", null, null);

        var refused = await call(RateLimitOptions.LoginPolicy, "203.0.113.7", null, null);

        Assert.Equal(429, refused.Status);
        Assert.NotNull(refused.RetryAfter);
        var problem = JsonDocument.Parse(refused.Body).RootElement;
        Assert.Equal("request.too_many", problem.GetProperty("code").GetString());
        Assert.StartsWith("Too many tries", problem.GetProperty("detail").GetString());
        // another address is not affected
        Assert.Equal(200, (await call(RateLimitOptions.LoginPolicy, "203.0.113.8", null, null)).Status);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Login_OnRailway_CountsTheAddressTheProxyWrote()
    {
        var call = Api(("RateLimits:LoginPerMinute", "1"), ("RAILWAY_PROJECT_ID", "p"));

        // every connection comes from the proxy; the callers differ
        Assert.Equal(200, (await call(RateLimitOptions.LoginPolicy, "100.64.0.2", null, "203.0.113.7")).Status);
        Assert.Equal(200, (await call(RateLimitOptions.LoginPolicy, "100.64.0.2", null, "203.0.113.8")).Status);
        Assert.Equal(429, (await call(RateLimitOptions.LoginPolicy, "100.64.0.3", null, "203.0.113.7")).Status);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Login_NoProxyKnown_AHeaderMadeByTheClientIsIgnored()
    {
        var call = Api(("RateLimits:LoginPerMinute", "1"));

        Assert.Equal(200, (await call(RateLimitOptions.LoginPolicy, "203.0.113.7", null, "10.0.0.1")).Status);
        Assert.Equal(429, (await call(RateLimitOptions.LoginPolicy, "203.0.113.7", null, "10.0.0.2")).Status);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Ai_CountsPerAccount_NotPerAddress()
    {
        var call = Api(("RateLimits:AiPerMinute", "2"));

        Assert.Equal(200, (await call(RateLimitOptions.AiPolicy, "203.0.113.7", 1, null)).Status);
        Assert.Equal(200, (await call(RateLimitOptions.AiPolicy, "203.0.113.8", 1, null)).Status);
        Assert.Equal(429, (await call(RateLimitOptions.AiPolicy, "203.0.113.9", 1, null)).Status);
        Assert.Equal(200, (await call(RateLimitOptions.AiPolicy, "203.0.113.7", 2, null)).Status);
    }
}
