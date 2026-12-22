using Npgsql;

namespace SmartMaint.PostgresTests;

/// <summary>
/// Which Postgres server the tests may use: the connection string in SMARTMAINT_TEST_DB, and only a server on this
/// machine. They create and drop their own database there, so they must never reach a shared one (Supabase).
/// </summary>
public static class TestServer
{
    public const string Variable = "SMARTMAINT_TEST_DB";

    public static string? ConnectionString =>
        Environment.GetEnvironmentVariable(Variable) is { } value && !string.IsNullOrWhiteSpace(value) ? value : null;

    /// <summary>Why the database tests are skipped; null = they run.</summary>
    public static string? SkipReason => ConnectionString is null
        ? $"{Variable} is not set: these tests need a Postgres server on this machine (CI has one)."
        : null;

    public static NpgsqlConnectionStringBuilder LocalOnly(string connectionString)
    {
        var server = new NpgsqlConnectionStringBuilder(connectionString);
        // A list of hosts ("localhost,db.example.com") is one string here, so it is refused as well.
        if (server.Host is not ("localhost" or "127.0.0.1"))
        {
            throw new InvalidOperationException(
                $"{Variable} points to \"{server.Host}\". These tests only run on localhost or 127.0.0.1.");
        }

        return server;
    }
}

/// <summary>A test that needs the database: skipped, with the reason, when there is none.</summary>
public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute() => Skip = TestServer.SkipReason!;
}

/// <summary>A [Theory] that needs the database: skipped, with the reason, when there is none.</summary>
public sealed class PostgresTheoryAttribute : TheoryAttribute
{
    public PostgresTheoryAttribute() => Skip = TestServer.SkipReason!;
}
