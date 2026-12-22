using Microsoft.EntityFrameworkCore;
using SmartMaint.Api.Data;
using SmartMaint.Api.Entities;
using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Buildings;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Entities.Core;
using SmartMaint.Api.Modules.Audit;
using SmartMaint.Api.Modules.CatalogAdmin.Dtos;

namespace SmartMaint.Api.Modules.CatalogAdmin;

/// <summary>
/// Each list follows the same three steps: Save = create (id null) or update, with a duplicate check;
/// Delete = only when nothing uses the item; fault categories and specialties can also be archived. <see cref="SaveAsync{T}"/> / <see cref="DeleteAsync{T}"/> hold the shared part.
/// </summary>
internal sealed class CatalogAdminService(AppDbContext db, IAuditService audit, TimeProvider clock) : ICatalogAdminService
{
    // ----- fault categories (ERD: CaseCategories) -----------------------------------------------------------------

    /// <summary>The group shown beside the name of a fault that is not linked to one asset type.</summary>
    private const string GeneralGroup = "General";

    /// <summary>
    /// Audit 22/12: the category of the maintenance job's work orders. It is not on the Admin's list: restored, customers
    /// could report it as a fault; renamed, the job would make a second one.
    /// </summary>
    private static bool IsSystem(string group, string name) =>
        group.Equals(CaseCategory.PreventiveGroup, StringComparison.OrdinalIgnoreCase)
        && name.Equals(CaseCategory.PreventiveName, StringComparison.OrdinalIgnoreCase);

    private async Task EnsureNotSystemAsync(long id, CancellationToken cancellationToken)
    {
        if (await db.CaseCategories.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, cancellationToken) is { } c
            && IsSystem(c.GroupName, c.Name))
        {
            throw CatalogAdminErrors.SystemItem();
        }
    }

    public async Task<IReadOnlyList<CaseCategoryAdminResponse>> ListCaseCategoriesAsync(CancellationToken cancellationToken) =>
        await db.CaseCategories.AsNoTracking()
            .Where(c => c.GroupName != CaseCategory.PreventiveGroup || c.Name != CaseCategory.PreventiveName)
            .OrderBy(c => c.ArchivedAt != null).ThenBy(c => c.Name)
            .Select(c => new CaseCategoryAdminResponse(
                c.Id, c.GroupName, c.Name, c.Description, c.AssetTypeId, c.AssetType == null ? null : c.AssetType.Name,
                c.ArchivedAt, db.Cases.Count(x => x.CategoryId == c.Id)))
            .ToListAsync(cancellationToken);

    public async Task<CaseCategoryAdminResponse> SaveCaseCategoryAsync(
        long? id, CaseCategoryRequest request, CancellationToken cancellationToken)
    {
        var assetType = request.AssetTypeId is { } typeId
            ? await db.AssetTypes.AsNoTracking().SingleOrDefaultAsync(t => t.Id == typeId, cancellationToken)
              ?? throw CatalogAdminErrors.UnknownAssetType()
            : null;
        var existing = id is { } current
            ? await db.CaseCategories.AsNoTracking().SingleOrDefaultAsync(c => c.Id == current, cancellationToken)
              ?? throw CatalogAdminErrors.NotFound()
            : null;

        // Faults made before the asset type existed keep their group until someone links them to another type.
        var group = existing is not null && existing.AssetTypeId == request.AssetTypeId
            ? existing.GroupName
            : assetType?.Name ?? GeneralGroup;
        var name = request.Name.Trim();
        if (IsSystem(group, name) || (existing is not null && IsSystem(existing.GroupName, existing.Name)))
        {
            throw CatalogAdminErrors.SystemItem();
        }

        var category = await SaveAsync(
            db.CaseCategories, id, AuditTarget.CaseCategory,
            c => c.GroupName.ToLower() == group.ToLower() && c.Name.ToLower() == name.ToLower(),
            c =>
            {
                c.GroupName = group;
                c.Name = name;
                c.Description = Blank(request.Description);
                c.AssetTypeId = request.AssetTypeId;
            },
            c => new { c.Id, c.GroupName, c.Name, c.AssetTypeId, c.ArchivedAt },
            cancellationToken);
        return (await ListCaseCategoriesAsync(cancellationToken)).Single(c => c.Id == category.Id);
    }

    public async Task<CaseCategoryAdminResponse> SetCaseCategoryArchivedAsync(long id, bool archived, CancellationToken cancellationToken)
    {
        await EnsureNotSystemAsync(id, cancellationToken);
        await SetArchivedAsync(
            db.CaseCategories, id, AuditTarget.CaseCategory, archived,
            c => new { c.Id, c.GroupName, c.Name, c.AssetTypeId, c.ArchivedAt }, cancellationToken);
        return (await ListCaseCategoriesAsync(cancellationToken)).Single(c => c.Id == id);
    }

    public async Task DeleteCaseCategoryAsync(long id, CancellationToken cancellationToken)
    {
        await EnsureNotSystemAsync(id, cancellationToken);
        await DeleteAsync(db.CaseCategories, id, AuditTarget.CaseCategory, () => db.Cases.CountAsync(c => c.CategoryId == id, cancellationToken),
            c => new { c.Id, c.GroupName, c.Name }, cancellationToken);
    }

    // ----- asset categories -------------------------------------------------------------------------------------

    public async Task<IReadOnlyList<AssetCategoryResponse>> ListAssetCategoriesAsync(CancellationToken cancellationToken) =>
        await db.AssetCategories.AsNoTracking()
            .OrderBy(c => c.CategoryName)
            .Select(c => new AssetCategoryResponse(
                c.Id, c.Code, c.CategoryName, c.Description, db.AssetTypes.Count(t => t.CategoryId == c.Id),
                db.Assets.Count(a => a.Type.CategoryId == c.Id)))
            .ToListAsync(cancellationToken);

    public async Task<AssetCategoryResponse> SaveAssetCategoryAsync(
        long? id, AssetCategoryRequest request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        var category = await SaveAsync(
            db.AssetCategories, id, AuditTarget.AssetCategory,
            c => c.Code == code,
            c =>
            {
                c.Code = code;
                c.CategoryName = request.CategoryName.Trim();
                c.Description = Blank(request.Description);
            },
            c => new { c.Id, c.Code, c.CategoryName, c.Description },
            cancellationToken);
        return (await ListAssetCategoriesAsync(cancellationToken)).Single(c => c.Id == category.Id);
    }

    public Task DeleteAssetCategoryAsync(long id, CancellationToken cancellationToken) =>
        DeleteAsync(db.AssetCategories, id, AuditTarget.AssetCategory,
            () => db.AssetTypes.CountAsync(t => t.CategoryId == id, cancellationToken),
            c => new { c.Id, c.Code, c.CategoryName }, cancellationToken);

    // ----- asset types ------------------------------------------------------------------------------------------

    public async Task<IReadOnlyList<AssetTypeResponse>> ListAssetTypesAsync(CancellationToken cancellationToken) =>
        await db.AssetTypes.AsNoTracking()
            .OrderBy(t => t.Category.CategoryName).ThenBy(t => t.Name)
            .Select(t => new AssetTypeResponse(
                t.Id, t.CategoryId, t.Category.CategoryName, t.Code, t.Name, t.Description,
                db.Assets.Count(a => a.TypeId == t.Id) + db.CaseCategories.Count(c => c.AssetTypeId == t.Id)
                + db.MaintenanceWorkOrderDetails.Count(d => d.AssetTypeId == t.Id) + db.AssetChangeItems.Count(i => i.TypeId == t.Id),
                db.Assets.Count(a => a.TypeId == t.Id), t.Tracking))
            .ToListAsync(cancellationToken);

    public async Task<AssetTypeResponse> SaveAssetTypeAsync(long? id, AssetTypeRequest request, CancellationToken cancellationToken)
    {
        if (!await db.AssetCategories.AnyAsync(c => c.Id == request.CategoryId, cancellationToken))
        {
            throw CatalogAdminErrors.UnknownCategory();
        }

        // Council 21/12: switching how a type is counted must not leave its assets in a state the other mode forbids.
        if (id is { } typeId && await db.AssetTypes.AsNoTracking().Where(t => t.Id == typeId).Select(t => (Entities.Buildings.AssetTracking?)t.Tracking)
                .SingleOrDefaultAsync(cancellationToken) is { } before && before != request.Tracking)
        {
            if (request.Tracking == Entities.Buildings.AssetTracking.Item
                && await db.Assets.AnyAsync(a => a.TypeId == typeId && a.Quantity > 1, cancellationToken))
            {
                throw CatalogAdminErrors.TrackingHasLots();
            }

            if (request.Tracking == Entities.Buildings.AssetTracking.Bulk && await db.MaintenanceWorkOrderAssets.AnyAsync(
                    a => a.Asset.TypeId == typeId && a.WorkOrderDetail.Trigger.Status != Entities.Maintenance.TriggerStatus.Archived,
                    cancellationToken))
            {
                throw CatalogAdminErrors.TrackingInPlan();
            }
        }

        var code = request.Code.Trim().ToUpperInvariant();
        var type = await SaveAsync(
            db.AssetTypes, id, AuditTarget.AssetType,
            t => t.Code == code,
            t =>
            {
                t.CategoryId = request.CategoryId;
                t.Code = code;
                t.Name = request.Name.Trim();
                t.Description = Blank(request.Description);
                t.Tracking = request.Tracking;
            },
            t => new { t.Id, t.CategoryId, t.Code, t.Name, t.Description, Tracking = t.Tracking.ToString() },
            cancellationToken);
        return (await ListAssetTypesAsync(cancellationToken)).Single(t => t.Id == type.Id);
    }

    public Task DeleteAssetTypeAsync(long id, CancellationToken cancellationToken) =>
        DeleteAsync(db.AssetTypes, id, AuditTarget.AssetType,
            async () => await db.Assets.CountAsync(a => a.TypeId == id, cancellationToken)
                        + await db.CaseCategories.CountAsync(c => c.AssetTypeId == id, cancellationToken)
                        + await db.MaintenanceWorkOrderDetails.CountAsync(d => d.AssetTypeId == id, cancellationToken)
                        + await db.AssetChangeItems.CountAsync(i => i.TypeId == id, cancellationToken),
            t => new { t.Id, t.Code, t.Name }, cancellationToken);

    // ----- manufacturers ----------------------------------------------------------------------------------------

    public async Task<IReadOnlyList<ManufacturerResponse>> ListManufacturersAsync(CancellationToken cancellationToken) =>
        await db.Manufacturers.AsNoTracking()
            .OrderBy(m => m.Name)
            .Select(m => new ManufacturerResponse(m.Id, m.Name, m.PhoneNumber, m.Email, db.Assets.Count(a => a.ManufacturerId == m.Id)))
            .ToListAsync(cancellationToken);

    public async Task<ManufacturerResponse> SaveManufacturerAsync(
        long? id, ManufacturerRequest request, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        var maker = await SaveAsync(
            db.Manufacturers, id, AuditTarget.Manufacturer,
            m => m.Name.ToLower() == name.ToLower(),
            m =>
            {
                m.Name = name;
                m.PhoneNumber = Blank(request.PhoneNumber);
                m.Email = Blank(request.Email)?.ToLowerInvariant();
            },
            m => new { m.Id, m.Name, m.PhoneNumber, m.Email },
            cancellationToken);
        return (await ListManufacturersAsync(cancellationToken)).Single(m => m.Id == maker.Id);
    }

    public Task DeleteManufacturerAsync(long id, CancellationToken cancellationToken) =>
        DeleteAsync(db.Manufacturers, id, AuditTarget.Manufacturer,
            async () => await db.Assets.CountAsync(a => a.ManufacturerId == id, cancellationToken)
                        + await db.AssetChangeItems.CountAsync(i => i.ManufacturerId == id, cancellationToken),
            m => new { m.Id, m.Name }, cancellationToken);

    // ----- specialties ------------------------------------------------------------------------------------------

    public async Task<IReadOnlyList<SpecialtyResponse>> ListSpecialtiesAsync(CancellationToken cancellationToken) =>
        await db.Specialties.AsNoTracking()
            .OrderBy(s => s.ArchivedAt != null).ThenBy(s => s.Name)
            .Select(s => new SpecialtyResponse(s.Id, s.Name, s.ArchivedAt, db.TechnicianSpecialties.Count(t => t.SpecialtyId == s.Id)))
            .ToListAsync(cancellationToken);

    public async Task<SpecialtyResponse> SaveSpecialtyAsync(long? id, SpecialtyRequest request, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        var specialty = await SaveAsync(
            db.Specialties, id, AuditTarget.Specialty,
            s => s.Name.ToLower() == name.ToLower(),
            s => s.Name = name,
            s => new { s.Id, s.Name },
            cancellationToken);
        return (await ListSpecialtiesAsync(cancellationToken)).Single(s => s.Id == specialty.Id);
    }

    public Task DeleteSpecialtyAsync(long id, CancellationToken cancellationToken) =>
        DeleteAsync(db.Specialties, id, AuditTarget.Specialty,
            () => db.TechnicianSpecialties.CountAsync(t => t.SpecialtyId == id, cancellationToken),
            s => new { s.Id, s.Name }, cancellationToken);

    public async Task<SpecialtyResponse> SetSpecialtyArchivedAsync(long id, bool archived, CancellationToken cancellationToken)
    {
        await SetArchivedAsync(db.Specialties, id, AuditTarget.Specialty, archived, s => new { s.Id, s.Name, s.ArchivedAt }, cancellationToken);
        return (await ListSpecialtiesAsync(cancellationToken)).Single(s => s.Id == id);
    }

    // ----- shared steps -----------------------------------------------------------------------------------------

    /// <summary>Create (id null) or update one item, refuse a duplicate, write the audit row with old / new values.</summary>
    private async Task<T> SaveAsync<T>(
        DbSet<T> set,
        long? id,
        AuditTarget target,
        System.Linq.Expressions.Expression<Func<T, bool>> sameKey,
        Action<T> apply,
        Func<T, object> snapshot,
        CancellationToken cancellationToken)
        where T : Entity, new()
    {
        var duplicate = await set.Where(sameKey).AnyAsync(x => x.Id != (id ?? 0), cancellationToken);
        if (duplicate)
        {
            throw CatalogAdminErrors.Duplicate();
        }

        T item;
        object? before = null;
        if (id is { } existingId)
        {
            item = await set.SingleOrDefaultAsync(x => x.Id == existingId, cancellationToken) ?? throw CatalogAdminErrors.NotFound();
            before = snapshot(item);
            apply(item);
        }
        else
        {
            item = new T();
            apply(item);
            set.Add(item);
            await db.SaveChangesAsync(cancellationToken);
        }

        audit.Record(target, item.Id, id is null ? AuditOperation.Create : AuditOperation.Update, before, snapshot(item));
        await db.SaveChangesAsync(cancellationToken);
        return item;
    }

    /// <summary>Delete one item only when <paramref name="usedBy"/> is 0.</summary>
    private async Task DeleteAsync<T>(
        DbSet<T> set, long id, AuditTarget target, Func<Task<int>> usedBy, Func<T, object> snapshot, CancellationToken cancellationToken)
        where T : Entity
    {
        var item = await set.SingleOrDefaultAsync(x => x.Id == id, cancellationToken) ?? throw CatalogAdminErrors.NotFound();
        var count = await usedBy();
        if (count > 0)
        {
            throw CatalogAdminErrors.InUse(count);
        }

        set.Remove(item);
        audit.Record(target, id, AuditOperation.Delete, snapshot(item), null);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Archive or restore one item. Doing it twice changes nothing.</summary>
    private async Task SetArchivedAsync<T>(
        DbSet<T> set, long id, AuditTarget target, bool archived, Func<T, object> snapshot, CancellationToken cancellationToken)
        where T : Entity, IArchivable
    {
        var item = await set.SingleOrDefaultAsync(x => x.Id == id, cancellationToken) ?? throw CatalogAdminErrors.NotFound();
        if (item.ArchivedAt is not null == archived)
        {
            return;
        }

        var before = snapshot(item);
        item.ArchivedAt = archived ? clock.GetUtcNow() : null;
        audit.Record(target, id, AuditOperation.Update, before, snapshot(item));
        await db.SaveChangesAsync(cancellationToken);
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
