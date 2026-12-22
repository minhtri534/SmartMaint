using Microsoft.EntityFrameworkCore;
using SmartMaint.Api.Data;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Core;

/// <summary>
/// BR-4: CI fails when an entity changed without a migration, or when database/Schema.sql (applied by hand on production)
/// misses one. Fix: scripts/db-add-migration.ps1, then scripts/db-schema.ps1. Neither test opens a connection.
/// </summary>
public sealed class MigrationGuardTests
{
    /// <summary>The same model options as DatabaseServiceCollectionExtensions; nothing listens at this address.</summary>
    private static AppDbContext Production() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseNpgsql("Host=nowhere.invalid;Database=none", npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history"))
        .UseSnakeCaseNamingConvention()
        .Options);

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public void EveryEntityChange_HasAMigration()
    {
        using var db = Production();

        Assert.False(db.Database.HasPendingModelChanges(), "An entity changed without a migration: run scripts/db-add-migration.ps1.");
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public void SchemaSql_ContainsEveryMigration()
    {
        using var db = Production();
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "database", "Schema.sql"))) root = root.Parent;
        Assert.NotNull(root);
        var script = File.ReadAllText(Path.Combine(root.FullName, "database", "Schema.sql"));

        Assert.All(db.Database.GetMigrations(), migration => Assert.Contains(migration, script));
    }
}
