using Microsoft.EntityFrameworkCore;
using SmartMaint.Api.Common.Errors;
using SmartMaint.Api.Entities;

namespace SmartMaint.Api.Data;

public static class VersionExtensions
{
    /// <summary>
    /// Refuses a form that was opened on an older version of the record. Null = the client did not say which version it
    /// read (the mobile app of 09/12): only saves at the same moment are caught then.
    /// </summary>
    public static void EnsureVersion(this IVersioned record, int? seen)
    {
        if (seen is { } version && version != record.Version)
        {
            throw ConcurrencyErrors.Changed();
        }
    }

    /// <summary>
    /// Counts a change of the record's child rows (costs, tasks, lines) as a change of the record itself, so its version
    /// goes up although none of its own columns changed.
    /// </summary>
    public static void Touch<T>(this DbContext db, T record) where T : class, IVersioned
    {
        var entry = db.Entry(record);
        if (entry.State == EntityState.Unchanged)
        {
            entry.Property(x => x.Version).IsModified = true;
        }
    }
}
