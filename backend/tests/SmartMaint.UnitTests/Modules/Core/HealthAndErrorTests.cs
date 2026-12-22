using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using SmartMaint.Api.Common.Errors;
using SmartMaint.Api.Data;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Core;

/// <summary>BR-4 (a forgotten migration is seen) and BR-7 (an unexpected error can be found in the log).</summary>
public sealed class HealthAndErrorTests
{
    private sealed class ListLogger<T> : ILogger<T>
    {
        public List<string> Lines { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Lines.Add(formatter(state, exception));
    }

    // ----- /health -----

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Health_DatabaseWithoutMigrations_IsHealthy()
    {
        await using var db = TestDbContextFactory.Create();

        var result = await new DatabaseHealthCheck(db, new ListLogger<DatabaseHealthCheck>()).CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Healthy, result.Status);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task Health_MigrationPending_IsUnhealthy_AndOnlyTheLogNamesIt()
    {
        await using var db = TestDbContextFactory.Create();
        var log = new ListLogger<DatabaseHealthCheck>();

        var result = new DatabaseHealthCheck(db, log).FromPending(["20261222_AddSomething"]);

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
        Assert.DoesNotContain("AddSomething", result.Description);
        Assert.Contains("20261222_AddSomething", Assert.Single(log.Lines));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task Health_NothingPending_IsHealthyAndLogsNothing()
    {
        await using var db = TestDbContextFactory.Create();
        var log = new ListLogger<DatabaseHealthCheck>();

        Assert.Equal(HealthStatus.Healthy, new DatabaseHealthCheck(db, log).FromPending([]).Status);
        Assert.Empty(log.Lines);
    }

    // ----- 500 answers -----

    private static async Task<(JsonElement Body, List<string> Log)> HandleAsync(Exception exception)
    {
        using var body = new MemoryStream();
        var context = new DefaultHttpContext();
        context.Request.Method = "GET";
        context.Request.Path = "/api/cases";
        context.Response.Body = body;
        var log = new ListLogger<GlobalExceptionHandler>();
        await new GlobalExceptionHandler(log).TryHandleAsync(context, exception, default);
        return (JsonDocument.Parse(body.ToArray()).RootElement.Clone(), log.Lines);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task UnexpectedError_TheReferenceInTheAnswerIsInTheLogLine()
    {
        var (body, log) = await HandleAsync(new InvalidOperationException("secret detail"));

        var reference = body.GetProperty("reference").GetString()!;
        Assert.Matches("^[0-9A-F]{8}$", reference);
        Assert.Contains(reference, Assert.Single(log));
        Assert.DoesNotContain("secret detail", body.GetRawText());
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task KnownError_HasNoReferenceAndIsNotLogged()
    {
        var (body, log) = await HandleAsync(new AppException(ErrorKind.NotFound, "case.not_found", "Case not found."));

        Assert.False(body.TryGetProperty("reference", out _));
        Assert.Empty(log);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task TwoErrors_GetTwoReferences()
    {
        var first = (await HandleAsync(new InvalidOperationException())).Body.GetProperty("reference").GetString();
        var second = (await HandleAsync(new InvalidOperationException())).Body.GetProperty("reference").GetString();

        Assert.NotEqual(first, second);
    }
}
