using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace SmartMaint.Api.Data;

/// <summary>Both do nothing on the in-memory database of the tests, which has no transactions and no locks.</summary>
public static class TransactionExtensions
{
    /// <summary>
    /// One transaction around a step that saves more than once (a new case's code exists only after the first save) or that
    /// checks something it must not lose before the save. Not committed = everything is rolled back.
    /// </summary>
    public static async Task<IDbContextTransaction?> BeginTransactionIfRelationalAsync(this DbContext db, CancellationToken cancellationToken) =>
        db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(cancellationToken) : null;

    /// <summary>
    /// Two requests that plan work for the same technician wait for each other from here until the first one's transaction
    /// ends, so the second one's "is the technician free" check sees the job the first one just gave.
    /// </summary>
    public static async Task LockTechnicianAsync(this DbContext db, long technicianId, CancellationToken cancellationToken)
    {
        if (db.Database.IsRelational())
        {
            await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({technicianId})", cancellationToken);
        }
    }
}
