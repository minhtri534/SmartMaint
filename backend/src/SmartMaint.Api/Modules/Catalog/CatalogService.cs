using Microsoft.EntityFrameworkCore;
using SmartMaint.Api.Common.Security;
using SmartMaint.Api.Data;
using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Modules.Catalog.Dtos;
using SmartMaint.Api.Modules.Facilities;

namespace SmartMaint.Api.Modules.Catalog;

internal sealed class CatalogService(AppDbContext db, ICurrentUser currentUser) : ICatalogService
{
    /// <summary>The group of the fault a customer picks when theirs is not in the list (seeded as Other / Other).</summary>
    internal const string OtherFault = "Other";

    public async Task<IReadOnlyList<ServiceTypeResponse>> GetServiceTypesAsync(CancellationToken cancellationToken) =>
        await db.CaseCategories.AsNoTracking()
            .Where(c => c.ArchivedAt == null)
            // Leader 09/12: "Other" (a fault not in the list) comes last, on the web and in the mobile app.
            .OrderBy(c => c.GroupName == OtherFault)
            .ThenBy(c => c.Name)
            .Select(c => new ServiceTypeResponse(c.Id, c.GroupName, c.Name, c.AssetTypeId))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<BuildingResponse>> GetBuildingsAsync(CancellationToken cancellationToken)
    {
        // Deleted places (meeting note 18/11, soft delete) are no longer offered.
        var buildings = await db.Buildings.AsNoTracking()
            .Where(b => b.DeletedAt == null)
            .Include(b => b.Floors.Where(f => f.DeletedAt == null)).ThenInclude(f => f.Rooms.Where(r => r.DeletedAt == null))
            .OrderBy(b => b.Name)
            .ToListAsync(cancellationToken);

        // Team note 23/12: a building without a primary staff member takes no request.
        var withPrimary = await db.StaffBuildingAssignments.AsNoTracking()
            .Where(a => a.IsPrimary && a.Staff.Status == UserStatus.Active).Select(a => a.BuildingId).ToListAsync(cancellationToken);
        return buildings
            .Select(b => new BuildingResponse(
                b.Id,
                b.Name,
                b.Floors
                    .OrderBy(f => FacilityService.FloorOrder(f.FloorNumber)).ThenBy(f => f.FloorNumber)
                    .Select(f => new FloorResponse(
                        f.Id,
                        f.DisplayName,
                        f.Rooms.OrderBy(r => r.RoomNumber).Select(r => new RoomResponse(r.Id, r.RoomNumber)).ToList()))
                    .ToList(),
                withPrimary.Contains(b.Id)))
            .ToList();
    }

    public async Task<IReadOnlyList<AssetOptionResponse>> GetAssetsAsync(long roomId, CancellationToken cancellationToken) =>
        await db.Assets.AsNoTracking()
            .Where(a => a.RoomId == roomId && a.RetiredAt == null)
            .OrderBy(a => a.Name)
            .Select(a => new AssetOptionResponse(a.Id, a.Name, a.RoomId, a.TypeId, a.Quantity))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<AssetTypeOptionResponse>> GetAssetTypesAsync(CancellationToken cancellationToken) =>
        await db.AssetTypes.AsNoTracking()
            .OrderBy(t => t.Category.CategoryName).ThenBy(t => t.Name)
            .Select(t => new AssetTypeOptionResponse(t.Id, t.Name, t.CategoryId, t.Category.CategoryName, t.Tracking))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ManufacturerOptionResponse>> GetManufacturersAsync(CancellationToken cancellationToken) =>
        await db.Manufacturers.AsNoTracking()
            .OrderBy(m => m.Name)
            .Select(m => new ManufacturerOptionResponse(m.Id, m.Name))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<SpecialtyOptionResponse>> GetSpecialtiesAsync(CancellationToken cancellationToken) =>
        await db.Specialties.AsNoTracking()
            .Where(s => s.ArchivedAt == null)
            .OrderBy(s => s.Name)
            .Select(s => new SpecialtyOptionResponse(s.Id, s.Name))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<TechnicianOptionResponse>> GetTechniciansAsync(
        CancellationToken cancellationToken, long? caseId = null) =>
        await TechnicianOptions.LoadAsync(db, currentUser.Id, caseId, cancellationToken);
}
