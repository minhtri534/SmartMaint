using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartMaint.Api.Data;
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
}
