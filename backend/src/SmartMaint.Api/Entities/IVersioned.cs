namespace SmartMaint.Api.Entities;

/// <summary>
/// NOT IN ERD v5 (audit 22/12): a record two people may work on at the same time. <see cref="Version"/> goes up with every
/// save (TimestampInterceptor) and is a concurrency token: of two saves at the same moment the second one fails (409
/// "data.changed", GlobalExceptionHandler). A form sends back the version it was opened with
/// (<see cref="SmartMaint.Api.Data.VersionExtensions.EnsureVersion"/>), so an old form cannot overwrite newer data.
/// </summary>
public interface IVersioned
{
    int Version { get; set; }
}
