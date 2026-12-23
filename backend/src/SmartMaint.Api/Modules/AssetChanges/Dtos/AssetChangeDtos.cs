using SmartMaint.Api.Entities.Buildings;
using SmartMaint.Api.Modules.Assets.Dtos;

namespace SmartMaint.Api.Modules.AssetChanges.Dtos;

// Meeting note 18/11 (decision 7), tree version of 24/11: a staff member edits buildings, floors, rooms and assets on the
// building tree; every edit is a line of their draft list (saved after each edit). A manager of the buildings it touches
// approves it (all lines applied at once) or rejects it with a reason. Names match
// frontend/src/features/asset-changes/types.ts.

/// <summary>
/// One line. Which fields count depends on <see cref="Kind"/>:
/// AddBuilding (Name, Address) · EditBuilding (BuildingId, Name, Address) · DeleteBuilding (BuildingId) ·
/// AddFloor (BuildingId or ParentKey of an AddBuilding line, Name = floor number) · RenameFloor (FloorId, Name) ·
/// DeleteFloor (FloorId) · AddRoom (FloorId or ParentKey of an AddFloor line, Name) · RenameRoom (RoomId, Name) ·
/// DeleteRoom (RoomId) · AddAsset (RoomId or ParentKey of an AddRoom line, Name, TypeId, ManufacturerId, HasCopyright,
/// WarrantyEndDate) · EditAsset (AssetId + the same fields; another room = a move) · RetireAsset (AssetId: the tree's
/// "Delete", kept in the history) · DeleteAsset (AssetId: only one never used in a case).
/// </summary>
public sealed record ChangeItemRequest(
    AssetChangeKind Kind,
    string Key,
    string? ParentKey,
    long? BuildingId,
    long? FloorId,
    long? RoomId,
    long? AssetId,
    string? Name,
    string? Address,
    long? TypeId,
    long? ManufacturerId,
    bool? HasCopyright,
    DateOnly? WarrantyEndDate,
    // Council 21/12. Add/EditBuilding: the specs. Add/RenameRoom: the room kind and AreaM2. Add/RenameFloor: Photo = the floor plan. Add/EditAsset: the asset's details;
    // Photo = a new image data URL, or the path the line or asset already has (kept).
    decimal? AreaM2 = null,
    int? BasementFloors = null,
    int? StairCount = null,
    int? YearInUse = null,
    RoomKind? RoomKind = null,
    int? Quantity = null,
    string? SerialNumber = null,
    string? Model = null,
    DateOnly? ProductionDate = null,
    DateOnly? InstallDate = null,
    string? Photo = null,
    IReadOnlyList<AssetSpecDto>? Specs = null,
    // Audit 22/12, edits only: UpdatedAt of the target when the line was written (sent back as the API gave it). Empty on
    // a new line = as it is at this save.
    DateTimeOffset? TargetUpdatedAt = null);

/// <summary>
/// A new list, or a whole list saved again (its lines are replaced): the tree saves after every edit.
/// <see cref="Version"/>: the version of the list the editor holds (not checked when empty).
/// </summary>
public sealed record ChangeListRequest(string Title, string? Note, IReadOnlyList<ChangeItemRequest> Items, int? Version = null);

public sealed record RejectChangeListRequest(string Reason, int? Version = null);

public enum ChangeListAction
{
    Edit,
    Submit,
    Delete,
    Approve,
    Reject,

    /// <summary>The writer takes a sent list back to Draft (BM02 SR-22: a list no single manager can approve).</summary>
    Withdraw,
}

public sealed record ChangePersonRef(long Id, string FullName);

public sealed record ChangeItemResponse(
    long Id,
    int Position,
    AssetChangeKind Kind,
    string Key,
    string? ParentKey,
    long? BuildingId,
    long? FloorId,
    long? RoomId,
    long? AssetId,
    string? Name,
    string? Address,
    long? TypeId,
    string? TypeName,
    long? ManufacturerId,
    string? ManufacturerName,
    bool? HasCopyright,
    DateOnly? WarrantyEndDate,
    string? TargetLabel,
    ChangePlaceRef? At,
    string? Problem,
    decimal? AreaM2,
    int? BasementFloors,
    int? StairCount,
    int? YearInUse,
    RoomKind? RoomKind,
    int? Quantity,
    string? SerialNumber,
    string? Model,
    DateOnly? ProductionDate,
    DateOnly? InstallDate,
    string? Photo,
    string? PhotoUrl,
    IReadOnlyList<AssetSpecDto> Specs,
    DateTimeOffset? TargetUpdatedAt);

/// <summary>
/// Where the existing thing a line works on is now (the tree marks every level above it): the building, floor and room
/// of a changed asset / room / floor, or of the place a new one goes in. Null for a line inside a new building.
/// </summary>
public sealed record ChangePlaceRef(long BuildingId, long? FloorId, long? RoomId);

/// <summary>One row of the list page. <see cref="BuildingNames"/>: the buildings it touches, new ones included.</summary>
public record ChangeListSummaryResponse(
    long Id,
    string Code,
    string Title,
    AssetChangeListStatus Status,
    IReadOnlyList<string> BuildingNames,
    int ItemCount,
    ChangePersonRef Staff,
    ChangePersonRef? Reviewer,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset? ReviewedAt);

/// <summary>
/// One list. A line's Problem says why it cannot be applied now (checked again on every read until approved): a list
/// with a problem cannot be sent or approved. <see cref="Version"/> goes back with a save, send, approval or rejection.
/// </summary>
public sealed record ChangeListDetailResponse(
    long Id,
    string Code,
    string Title,
    AssetChangeListStatus Status,
    IReadOnlyList<string> BuildingNames,
    int ItemCount,
    ChangePersonRef Staff,
    ChangePersonRef? Reviewer,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset? ReviewedAt,
    string? Note,
    string? RejectReason,
    IReadOnlyList<ChangeItemResponse> Items,
    IReadOnlyList<ChangeListAction> AllowedActions,
    int Version)
    : ChangeListSummaryResponse(
        Id, Code, Title, Status, BuildingNames, ItemCount, Staff, Reviewer, UpdatedAt, SubmittedAt, ReviewedAt);
