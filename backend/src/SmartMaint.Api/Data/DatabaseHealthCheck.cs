using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace SmartMaint.Api.Data;

/// <summary>
/// /health: the database answers and has every migration of this build. Production never migrates by itself
/// (database/Schema.sql is applied by hand), so a forgotten migration would otherwise only show as errors on the pages.
/// </summary>
internal sealed class DatabaseHealthCheck(AppDbContext db, ILogger<DatabaseHealthCheck> logger) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        if (!await db.Database.CanConnectAsync(cancellationToken))
        {
            return HealthCheckResult.Unhealthy("Cannot connect to the database.");
        }

        // The in-memory test database has no migrations.
        if (!db.Database.IsRelational())
        {
            return HealthCheckResult.Healthy();
        }

        return FromPending([.. await db.Database.GetPendingMigrationsAsync(cancellationToken)]);
    }

    /// <summary>The names go to the log only: /health is public.</summary>
    internal HealthCheckResult FromPending(IReadOnlyList<string> pending)
    {
        if (pending.Count == 0)
        {
            return HealthCheckResult.Healthy();
        }

        logger.LogError("The database misses {Count} migration(s): {Migrations}. Apply database/Schema.sql.",
            pending.Count, string.Join(", ", pending));
        return HealthCheckResult.Unhealthy("The database is not up to date.");
    }
}
