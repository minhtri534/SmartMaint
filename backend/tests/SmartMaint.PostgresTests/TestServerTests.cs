using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using SmartMaint.Api.Data;
using SmartMaint.Api.Data.Seed;

namespace SmartMaint.PostgresTests;

/// <summary>What can be checked without a database, so it also runs on a developer's machine. Nothing here connects.</summary>
public sealed class TestServerTests
{
    private const string Local = "Host=localhost;Username=postgres;Database=none";

    [Theory]
    [Trait(TestType.Key, TestType.Normal)]
    [InlineData("Host=localhost;Username=postgres")]
    [InlineData("Host=127.0.0.1;Port=5433;Username=postgres")]
    public void LocalServer_IsAccepted(string connectionString) =>
        Assert.NotNull(TestServer.LocalOnly(connectionString));

    [Theory]
    [Trait(TestType.Key, TestType.Abnormal)]
    [InlineData("Host=db.example.com;Username=postgres")]
    [InlineData("Host=10.0.0.5;Username=postgres")]
    public void OtherServer_IsRefused(string connectionString) =>
        Assert.Contains(TestServer.Variable, Assert.Throws<InvalidOperationException>(() => TestServer.LocalOnly(connectionString)).Message);

    [Theory]
    [Trait(TestType.Key, TestType.Boundary)]
    [InlineData("Host=localhost,db.example.com;Username=postgres")]
    [InlineData("Host=localhost.example.com;Username=postgres")]
    [InlineData("Username=postgres")]
    public void LocalNameInsideAnotherHostOrNoHost_IsRefused(string connectionString) =>
        Assert.Throws<InvalidOperationException>(() => TestServer.LocalOnly(connectionString));

    /// <summary>Every service, controller and background job of the API can be created from its registrations.</summary>
    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task EveryController_CanBeCreated()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"smartmaint_test_{Guid.NewGuid():N}");
        await using (var app = PostgresApi.Build(Local, folder, new PostgresApi.ErrorLog()))
        {
            using var scope = app.Services.CreateScope();
            var controllers = scope.ServiceProvider.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items
                .OfType<ControllerActionDescriptor>().Select(a => a.ControllerTypeInfo).Distinct().ToList();

            Assert.NotEmpty(controllers);
            Assert.All(controllers, c => ActivatorUtilities.CreateInstance(scope.ServiceProvider, c));
        }

        Directory.Delete(folder, recursive: true);
    }

    /// <summary>
    /// DatabaseInitializer sends Data.sql through EF, which treats the text as a format string: a single brace (the JSON of
    /// an asset's specs) broke every local start until 22/12.
    /// </summary>
    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public void DataSql_CanBeSentByEf()
    {
        var sql = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, DatabaseInitializer.SeedFileName));
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(Local).Options);

        var command = db.GetService<IRawSqlCommandBuilder>().Build(DatabaseInitializer.EscapeBraces(sql), [], db.Model);

        Assert.Equal(sql, command.RelationalCommand.CommandText);
    }
}
