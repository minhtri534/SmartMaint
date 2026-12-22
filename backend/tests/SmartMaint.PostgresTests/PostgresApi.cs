using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using SmartMaint.Api.Common.Extensions;
using SmartMaint.Api.Controllers;
using SmartMaint.Api.Data;
using SmartMaint.Api.Data.Seed;
using SmartMaint.Api.Modules;

namespace SmartMaint.PostgresTests;

/// <summary>
/// The whole API on a free local port with its own new database: every migration and Data.sql (run twice) are applied
/// first. The tests call it over HTTP, so routing, JSON, validation, JWT and roles are the real ones.
/// </summary>
public sealed class PostgresApi : IAsyncLifetime
{
    /// <summary>The password of every demo account. It is written in one place only: the top of database/Data.sql.</summary>
    private static readonly string DemoPassword = File
        .ReadLines(Path.Combine(AppContext.BaseDirectory, DatabaseInitializer.SeedFileName))
        .First(l => l.StartsWith("-- all use the password:", StringComparison.Ordinal)).Split(':', 2)[1].Trim();

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"smartmaint_test_{Guid.NewGuid():N}");
    private readonly ErrorLog _errors = new();
    private readonly Dictionary<string, string> _tokens = [];
    private readonly HttpClient _http = new();
    private WebApplication? _app;
    private NpgsqlConnectionStringBuilder? _server;
    private string _database = string.Empty;

    public IServiceProvider Services => _app!.Services;

    /// <summary>Rows per table after the first and after the second run of Data.sql.</summary>
    public IReadOnlyDictionary<string, long> RowsAfterFirstSeed { get; private set; } = new Dictionary<string, long>();
    public IReadOnlyDictionary<string, long> RowsAfterSecondSeed { get; private set; } = new Dictionary<string, long>();

    public async Task InitializeAsync()
    {
        // xUnit creates the fixture even when all its tests are skipped.
        if (TestServer.ConnectionString is not { } connectionString)
        {
            return;
        }

        _server = TestServer.LocalOnly(connectionString);
        _database = $"smartmaint_test_{Guid.NewGuid():N}";
        await OnServerAsync($"CREATE DATABASE {_database}");
        try
        {
            _app = Build(new NpgsqlConnectionStringBuilder(_server.ConnectionString) { Database = _database }.ConnectionString, _folder, _errors);
            // The same call as the API's own start-up in development.
            await DatabaseInitializer.InitializeAsync(_app.Services);
            RowsAfterFirstSeed = await CountRowsAsync();
            await DatabaseInitializer.InitializeAsync(_app.Services);
            RowsAfterSecondSeed = await CountRowsAsync();
            await _app.StartAsync();
            _http.BaseAddress = new Uri(_app.Urls.First());
        }
        catch
        {
            await DisposeAsync();
            throw;
        }
    }

    public async Task DisposeAsync()
    {
        _http.Dispose();
        if (_app is not null)
        {
            await _app.StopAsync();
            await _app.DisposeAsync();
            _app = null;
        }

        if (_server is not null)
        {
            NpgsqlConnection.ClearAllPools();
            await OnServerAsync($"DROP DATABASE IF EXISTS {_database} WITH (FORCE)");
            _server = null;
        }

        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    /// <summary>
    /// The services and the request pipeline of Program.cs. Its settings come only from here: .env, appsettings and the
    /// environment of this machine are not read, so no real database, storage, e-mail or AI service is reachable.
    /// </summary>
    internal static WebApplication Build(string connectionString, string folder, ILoggerProvider errors)
    {
        Directory.CreateDirectory(folder);
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            // The controllers are looked up in the assembly of this name.
            ApplicationName = typeof(AuthController).Assembly.GetName().Name,
            EnvironmentName = "Testing",
            ContentRootPath = folder,
        });
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = connectionString,
            ["Database:MigrateAndSeedOnStartup"] = "true",
            ["Jwt:SigningKey"] = $"{Guid.NewGuid():N}{Guid.NewGuid():N}",
            // The background jobs are called by the tests themselves.
            ["Jobs:SlaReminderMinutes"] = "0",
            ["Jobs:MaintenanceGeneratorMinutes"] = "0",
            ["Jobs:EmergencyWatchMinutes"] = "0",
        });
        builder.Logging.ClearProviders().AddProvider(errors);
        builder.Services
            .AddModules(builder.Configuration)
            .AddDatabase(builder.Configuration)
            .AddFileStorage(builder.Configuration)
            .AddAiGateway(builder.Configuration)
            .AddApi(builder.Configuration);

        var app = builder.Build();
        app.Urls.Add("http://127.0.0.1:0");
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();
        app.MapControllers();
        return app;
    }

    /// <summary>GET as this demo account (its username in Data.sql); the answer must be a success.</summary>
    public Task<JsonNode> GetAsync(string username, string url) => SendAsync(username, HttpMethod.Get, url);

    public Task<JsonNode> PostAsync(string username, string url, object? body = null) => SendAsync(username, HttpMethod.Post, url, body);

    public Task<JsonNode> PutAsync(string username, string url, object body) => SendAsync(username, HttpMethod.Put, url, body);

    /// <summary>Only the status: for the calls a role may not make, and for files.</summary>
    public async Task<HttpStatusCode> StatusAsync(string username, string url)
    {
        using var response = await CallAsync(username, HttpMethod.Get, url, null);
        if (response.StatusCode >= HttpStatusCode.InternalServerError)
        {
            Assert.Fail(await DescribeAsync(username, HttpMethod.Get, url, response));
        }

        return response.StatusCode;
    }

    private async Task<JsonNode> SendAsync(string username, HttpMethod method, string url, object? body = null)
    {
        using var response = await CallAsync(username, method, url, body);
        Assert.True(response.IsSuccessStatusCode, await DescribeAsync(username, method, url, response));
        return (await response.Content.ReadFromJsonAsync<JsonNode>())!;
    }

    private async Task<HttpResponseMessage> CallAsync(string username, HttpMethod method, string url, object? body)
    {
        _errors.Last = null;
        using var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await TokenAsync(username));
        request.Content = body is null ? null : JsonContent.Create(body);
        return await _http.SendAsync(request);
    }

    private async Task<string> DescribeAsync(string username, HttpMethod method, string url, HttpResponseMessage response) =>
        $"{method} {url} as {username}: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}{Environment.NewLine}{_errors.Last}";

    /// <summary>Signs in through the API once per account.</summary>
    private async Task<string> TokenAsync(string username)
    {
        if (_tokens.TryGetValue(username, out var known))
        {
            return known;
        }

        string email;
        using (var scope = Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            email = await db.Accounts.Where(a => a.Username == username).Select(a => a.Email).SingleAsync();
        }

        using var response = await _http.PostAsJsonAsync("/api/auth/login", new { login = email, password = DemoPassword });
        Assert.True(response.IsSuccessStatusCode, await DescribeAsync(username, HttpMethod.Post, "/api/auth/login", response));
        return _tokens[username] = (await response.Content.ReadFromJsonAsync<JsonNode>())!["accessToken"]!.GetValue<string>();
    }

    private async Task OnServerAsync(string sql)
    {
        // The server's own "postgres" database always exists; the one named in the variable may not.
        await using var connection = await OpenAsync("postgres");
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private async Task<NpgsqlConnection> OpenAsync(string database)
    {
        var connection = new NpgsqlConnection(
            new NpgsqlConnectionStringBuilder(_server!.ConnectionString) { Database = database }.ConnectionString);
        await connection.OpenAsync();
        return connection;
    }

    private async Task<Dictionary<string, long>> CountRowsAsync()
    {
        await using var connection = await OpenAsync(_database);
        var tables = new List<string>();
        await using (var command = new NpgsqlCommand("SELECT tablename::text FROM pg_tables WHERE schemaname = 'public'", connection))
        await using (var reader = await command.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                tables.Add(reader.GetString(0));
            }
        }

        var rows = new Dictionary<string, long>();
        foreach (var table in tables)
        {
            await using var command = new NpgsqlCommand($"SELECT count(*) FROM \"{table}\"", connection);
            rows[table] = (long)(await command.ExecuteScalarAsync())!;
        }

        return rows;
    }

    /// <summary>Keeps the last error the API logged, so a failed call shows the exception and not only "500".</summary>
    internal sealed class ErrorLog : ILoggerProvider, ILogger
    {
        public string? Last { get; set; }

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Error;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
            {
                Last = $"{formatter(state, exception)}{Environment.NewLine}{exception}";
            }
        }

        public void Dispose()
        {
        }
    }
}

/// <summary>All database tests share one API and database, and run one after the other.</summary>
[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresApi>
{
    public const string Name = "postgres";
}
