using SmartMaint.Api.Common.Models;
using SmartMaint.Api.Entities.Buildings;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Entities.Maintenance;

namespace SmartMaint.Api.Modules.Assets.Dtos;

// F1 assets. Names match frontend/src/features/assets/types.ts.

/// <summary>AST-02 filters.</summary>
public sealed record AssetListQuery : PageRequest
{
    public long? BuildingId { get; init; }
    public long? RoomId { get; init; }
    public long? CategoryId { get; init; }
    public long? TypeId { get; init; }

    /// <summary>Matches the asset name.</summary>
    public string? Search { get; init; }

    public bool IncludeRetired { get; init; }

    public AssetListStatus? Status { get; init; }

    /// <summary>"name_asc", "name_desc", "warranty_asc" or "warranty_desc"; empty = by place.</summary>
    public string? Sort { get; init; }
}

/// <summary>The status filter of the asset list: the same three states as the pill on each row.</summary>
public enum AssetListStatus
{
    InService,
    OpenCase,
    Retired,
}

/// <summary>Where an asset is. <see cref="FloorId"/> came last (03/12) so the web can link the staff to the room's floor on
/// the Buildings page.</summary>
public sealed record AssetLocationResponse(
    long BuildingId, string BuildingName, string FloorName, long RoomId, string RoomName, long FloorId,
    RoomKind RoomKind = RoomKind.Leased);

/// <summary>One row of AST-02.</summary>
public record AssetSummaryResponse(
    long Id,
    string Name,
    long TypeId,
    string TypeName,
    string CategoryName,
    string? ManufacturerName,
    AssetLocationResponse Location,
    DateOnly? WarrantyEndDate,
    bool UnderWarranty,
    bool HasCopyright,
    DateTimeOffset? RetiredAt,
    int OpenCases,
    AssetTracking Tracking = AssetTracking.Item,
    int Quantity = 1,
    AssetInfoResponse? Info = null);

public enum AssetAction
{
    /// <summary>Staff of the building: put this asset in a change list (edit, retire or delete it there).</summary>
    ProposeChange,
}

/// <summary>
/// A case of this asset (G5 maintenance history). Never sent to the Administrator (BR-11). <see cref="Title"/> is null for
/// a case of a building the caller does not look after (the asset was moved from there).
/// </summary>
public sealed record AssetCaseResponse(
    long Id,
    string Code,
    string? Title,
    CaseStatus Status,
    DateTimeOffset SubmittedAt,
    DateTimeOffset? ClosedAt);

/// <summary>
/// Council 21/12 (comment 6): a maintenance plan the asset is on (not archived or rejected) and its next due day (empty
/// while the plan waits for approval or after its end). <see cref="AutoAdded"/>: it joined the plan by itself.
/// </summary>
public sealed record AssetPlanResponse(
    long PlanId,
    string PlanName,
    TriggerStatus Status,
    int Frequency,
    FrequencyUnit FrequencyType,
    DateOnly? NextDueDate,
    string? TechnicianName,
    bool AutoAdded);

/// <summary>
/// AST-03. <see cref="History"/> is null for the Administrator (no case content, BR-11); <see cref="CaseCount"/> is
/// always there. <see cref="Plans"/> (council 21/12) is sent to staff and managers only.
/// </summary>
public sealed record AssetDetailResponse(
    long Id,
    string Name,
    long TypeId,
    string TypeName,
    string CategoryName,
    string? ManufacturerName,
    AssetLocationResponse Location,
    DateOnly? WarrantyEndDate,
    bool UnderWarranty,
    bool HasCopyright,
    DateTimeOffset? RetiredAt,
    int OpenCases,
    long? ManufacturerId,
    DateTimeOffset CreatedAt,
    int CaseCount,
    IReadOnlyList<AssetCaseResponse>? History,
    int RepairsLast12Months,
    bool FrequentFailure,
    IReadOnlyList<AssetAction> AllowedActions,
    AssetTracking Tracking,
    int Quantity,
    AssetInfoResponse Info,
    IReadOnlyList<AssetPlanResponse>? Plans = null)
    : AssetSummaryResponse(
        Id, Name, TypeId, TypeName, CategoryName, ManufacturerName, Location, WarrantyEndDate, UnderWarranty,
        HasCopyright, RetiredAt, OpenCases, Tracking, Quantity, Info);

/// <summary>One row of an asset's specs, e.g. "Capacity" / "18,000 BTU".</summary>
public sealed record AssetSpecDto(string Name, string Value);

/// <summary>
/// Council 21/12: the asset's own details. <see cref="PhotoPath"/> is sent back unchanged to keep the photo;
/// <see cref="PhotoUrl"/> shows it (signed for an hour). <see cref="UpdatedAt"/> goes back on a setup request line that
/// edits the asset (<c>TargetUpdatedAt</c>).
/// </summary>
public sealed record AssetInfoResponse(
    string? SerialNumber,
    string? Model,
    DateOnly? ProductionDate,
    DateOnly? InstallDate,
    string? PhotoPath,
    string? PhotoUrl,
    IReadOnlyList<AssetSpecDto> Specs,
    DateTimeOffset? UpdatedAt = null);

/// <summary>AST-04. ERD: Assets(Name, RoomID, TypeID, ManufacturerID, HasCopyright, WarrantyEndDate).</summary>
public sealed record AssetRequest(
    string Name,
    long RoomId,
    long TypeId,
    long? ManufacturerId,
    bool HasCopyright,
    DateOnly? WarrantyEndDate,
    int Quantity = 1,
    string? SerialNumber = null,
    string? Model = null,
    DateOnly? ProductionDate = null,
    DateOnly? InstallDate = null,
    string? PhotoPath = null,
    IReadOnlyList<AssetSpecDto>? Specs = null);

/// <summary>AST-07: where a scanned QR label should send the caller.</summary>
public sealed record QrTargetResponse(
    long Id,
    string Name,
    long TypeId,
    AssetLocationResponse Location,
    bool IsRetired,
    bool CanReport,
    bool CanOpenDetail);
