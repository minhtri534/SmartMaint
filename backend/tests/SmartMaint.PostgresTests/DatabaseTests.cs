using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SmartMaint.Api.Data;
using SmartMaint.Api.Data.Seed;
using SmartMaint.Api.Modules.Cases;
using SmartMaint.Api.Modules.Maintenance;

namespace SmartMaint.PostgresTests;

/// <summary>The schema, the seed and the background jobs on Postgres (finding BR-3).</summary>
[Collection(PostgresCollection.Name)]
public sealed class DatabaseTests(PostgresApi api)
{
    [PostgresFact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Migrations_AreAllApplied_AndMatchTheModel()
    {
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.False(db.Database.HasPendingModelChanges(), "The entities changed without a migration (scripts/db-add-migration.ps1).");
    }

    [PostgresFact]
    [Trait(TestType.Key, TestType.Boundary)]
    public void DataSql_RunTwice_AddsNothingTheSecondTime()
    {
        Assert.All(new[] { "accounts", "assets", "cases", "costs", "maintenance_plans", "asset_change_lists" },
            table => Assert.True(api.RowsAfterFirstSeed[table] > 0, $"Data.sql left {table} empty."));
        Assert.Equal(api.RowsAfterFirstSeed.OrderBy(r => r.Key), api.RowsAfterSecondSeed.OrderBy(r => r.Key));
    }

    /// <summary>A failing job is only logged, so nobody would see a query Postgres refuses.</summary>
    [PostgresFact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task BackgroundJobs_Run_AndTheSecondRunMakesNoWorkOrder()
    {
        using var scope = api.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ISlaReminder>().RunOnceAsync(default);
        await scope.ServiceProvider.GetRequiredService<IEmergencyWatch>().RunOnceAsync(default);
        var generator = scope.ServiceProvider.GetRequiredService<IMaintenanceGenerator>();
        await generator.RunOnceAsync(default);

        // The seeded air conditioner plan is due in two days and makes its work orders three days ahead.
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.True(await db.Cases.AnyAsync(c => c.TriggerWorkOrderId != null && c.Asset!.Name.Contains("#AC-501")));
        Assert.Equal(0, await generator.RunOnceAsync(default));
    }

    /// <summary>25/12: the database itself refuses a second building to a primary, whatever the API checked.</summary>
    [PostgresFact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task StaffPrimaryOfTwoBuildings_IsRefusedByTheDatabase()
    {
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(); // never committed
        await db.Database.ExecuteSqlRawAsync(
            "UPDATE staff_building_assignments SET is_primary = false WHERE staff_id = (SELECT id FROM accounts WHERE username = 'staff')");

        var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(
            "UPDATE staff_building_assignments SET is_primary = true WHERE staff_id = (SELECT id FROM accounts WHERE username = 'tuan')"));

        Assert.Equal("ix_staff_building_assignments_primary_staff", error.ConstraintName);
    }

    /// <summary>23/12: the year of an asset is not lost with its column; going back restores it.</summary>
    [PostgresFact]
    [Trait(TestType.Key, TestType.Boundary)]
    public async Task DropYearMade_MovesTheYearIntoTheSpecs_AndDownBringsItBack()
    {
        var name = $"smartmaint_test_{Guid.NewGuid():N}";
        var server = TestServer.LocalOnly(TestServer.ConnectionString!);
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(new NpgsqlConnectionStringBuilder(server.ConnectionString) { Database = name, Pooling = false }.ConnectionString,
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history"))
            .UseSnakeCaseNamingConvention()
            .Options;
        await using var db = new AppDbContext(options);
        try
        {
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("AddFloorPlansAreasAndProductionDates");
            var seed = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, DatabaseInitializer.SeedFileName));
            await db.Database.ExecuteSqlRawAsync(seed.Replace("{", "{{").Replace("}", "}}"));
            await db.Database.ExecuteSqlRawAsync("UPDATE assets SET year_made = 2021 WHERE name LIKE '%#AC-501%' OR name LIKE '%#AC-502%'");

            await migrator.MigrateAsync("DropYearMade");

            var specs = await db.Assets.AsNoTracking().Where(a => a.Name.Contains("#AC-50")).OrderBy(a => a.Name).Select(a => a.Specs).ToListAsync();
            Assert.All(specs, s => Assert.Equal("2021", s!.Single(x => x.Name == "Year made").Value));
            Assert.Contains(specs[0]!, x => x.Name == "Capacity");
            var elevator = await db.Assets.AsNoTracking().Where(a => a.Name.Contains("#EV-01")).Select(a => a.Specs).SingleAsync();
            Assert.DoesNotContain(elevator!, x => x.Name == "Year made");

            await migrator.MigrateAsync("AddFloorPlansAreasAndProductionDates");

            var years = await db.Database.SqlQueryRaw<int>("SELECT year_made AS \"Value\" FROM assets WHERE year_made IS NOT NULL").ToListAsync();
            Assert.Equal([2021, 2021], years);
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }
}
