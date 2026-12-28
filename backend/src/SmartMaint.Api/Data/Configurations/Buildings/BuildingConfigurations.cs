using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartMaint.Api.Data.Conventions;
using SmartMaint.Api.Entities.Buildings;

namespace SmartMaint.Api.Data.Configurations.Buildings;

internal sealed class BuildingConfiguration : IEntityTypeConfiguration<Building>
{
    public void Configure(EntityTypeBuilder<Building> builder)
    {
        builder.ToTable("buildings", t =>
        {
            t.HasCheckConstraint("ck_buildings_area_m2", "area_m2 IS NULL OR area_m2 > 0");
            t.HasCheckConstraint("ck_buildings_basement_floors", "basement_floors IS NULL OR basement_floors BETWEEN 0 AND 10");
            t.HasCheckConstraint("ck_buildings_stair_count", "stair_count IS NULL OR stair_count BETWEEN 0 AND 50");
            t.HasCheckConstraint("ck_buildings_year_in_use", "year_in_use IS NULL OR year_in_use BETWEEN 1900 AND 2100");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityAlwaysColumn();
        builder.Property(x => x.Name).HasMaxLength(100);
        builder.Property(x => x.Address).HasMaxLength(200);
        builder.Property(x => x.AreaM2).HasPrecision(10, 2);
        // The name of a deleted building, floor or room, or of a retired asset, can be used again: only rows in use count.
        builder.HasIndex(x => x.Name).IsUnique().HasFilter("deleted_at IS NULL");
    }
}

internal sealed class FloorConfiguration : IEntityTypeConfiguration<Floor>
{
    public void Configure(EntityTypeBuilder<Floor> builder)
    {
        builder.ToTable("floors");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityAlwaysColumn();
        builder.Property(x => x.FloorNumber).HasMaxLength(10);
        builder.Property(x => x.PlanPath).HasMaxLength(300);
        builder.Ignore(x => x.DisplayName);
        builder.HasOne(x => x.Building).WithMany(x => x.Floors).HasForeignKey(x => x.BuildingId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.BuildingId, x.FloorNumber }).IsUnique().HasFilter("deleted_at IS NULL");
    }
}

internal sealed class RoomConfiguration : IEntityTypeConfiguration<Room>
{
    public void Configure(EntityTypeBuilder<Room> builder)
    {
        builder.ToTable("rooms", t =>
        {
            t.HasEnumCheck<RoomKind>("kind");
            t.HasCheckConstraint("ck_rooms_area_m2", "area_m2 IS NULL OR area_m2 > 0");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityAlwaysColumn();
        builder.Property(x => x.RoomNumber).HasMaxLength(50);
        builder.Property(x => x.AreaM2).HasPrecision(10, 2);
        builder.Property(x => x.Kind).HasEnumText().HasDefaultValue(RoomKind.Leased).HasSentinel((RoomKind)(-1));
        builder.HasOne(x => x.Floor).WithMany(x => x.Rooms).HasForeignKey(x => x.FloorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.FloorId, x.RoomNumber }).IsUnique().HasFilter("deleted_at IS NULL");
    }
}

internal sealed class AssetCategoryConfiguration : IEntityTypeConfiguration<AssetCategory>
{
    public void Configure(EntityTypeBuilder<AssetCategory> builder)
    {
        builder.ToTable("asset_categories");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityAlwaysColumn();
        builder.Property(x => x.Code).HasMaxLength(20);
        builder.Property(x => x.CategoryName).HasMaxLength(100);
        builder.Property(x => x.Description).HasMaxLength(300);
        builder.HasIndex(x => x.Code).IsUnique();
    }
}

internal sealed class AssetTypeConfiguration : IEntityTypeConfiguration<AssetType>
{
    public void Configure(EntityTypeBuilder<AssetType> builder)
    {
        builder.ToTable("asset_types", t => t.HasEnumCheck<AssetTracking>("tracking"));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityAlwaysColumn();
        builder.Property(x => x.Code).HasMaxLength(20);
        builder.Property(x => x.Name).HasMaxLength(100);
        builder.Property(x => x.Description).HasMaxLength(300);
        builder.Property(x => x.Tracking).HasEnumText().HasDefaultValue(AssetTracking.Item).HasSentinel((AssetTracking)(-1));
        builder.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.Code).IsUnique();
    }
}

internal sealed class ManufacturerConfiguration : IEntityTypeConfiguration<Manufacturer>
{
    public void Configure(EntityTypeBuilder<Manufacturer> builder)
    {
        builder.ToTable("manufacturers");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityAlwaysColumn();
        builder.Property(x => x.Name).HasMaxLength(100);
        builder.Property(x => x.PhoneNumber).HasMaxLength(20);
        builder.Property(x => x.Email).HasMaxLength(254);
        builder.HasIndex(x => x.Name).IsUnique();
    }
}

internal sealed class AssetConfiguration : IEntityTypeConfiguration<Asset>
{
    public void Configure(EntityTypeBuilder<Asset> builder)
    {
        builder.ToTable("assets", t =>
        {
            t.HasCheckConstraint("ck_assets_quantity", "quantity BETWEEN 1 AND 100000");
            t.HasCheckConstraint("ck_assets_production_date", "production_date IS NULL OR production_date >= DATE '1950-01-01'");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityAlwaysColumn();
        builder.Property(x => x.Name).HasMaxLength(150);
        builder.Property(x => x.Quantity).HasDefaultValue(1).HasSentinel(0);
        builder.Property(x => x.SerialNumber).HasMaxLength(100);
        builder.Property(x => x.Model).HasMaxLength(100);
        builder.Property(x => x.PhotoPath).HasMaxLength(300);
        builder.OwnsMany(x => x.Specs, s => s.ToJson("specs"));
        builder.Ignore(x => x.IsRetired);
        builder.HasOne(x => x.Room).WithMany().HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Type).WithMany().HasForeignKey(x => x.TypeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Manufacturer).WithMany().HasForeignKey(x => x.ManufacturerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.RoomId, x.Name }).IsUnique().HasFilter("retired_at IS NULL");
    }
}

internal sealed class StaffBuildingAssignmentConfiguration : IEntityTypeConfiguration<StaffBuildingAssignment>
{
    public void Configure(EntityTypeBuilder<StaffBuildingAssignment> builder)
    {
        builder.ToTable("staff_building_assignments");
        builder.HasKey(x => new { x.StaffId, x.BuildingId });
        builder.HasOne(x => x.Staff).WithMany().HasForeignKey(x => x.StaffId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Building).WithMany().HasForeignKey(x => x.BuildingId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.BuildingId);
        // E8: one primary staff member per building at most.
        builder.HasIndex(x => x.BuildingId, "Primary").IsUnique()
            .HasFilter("is_primary").HasDatabaseName("ix_staff_building_assignments_primary");
        // Leader 25/12: and a staff member is the primary of one building at most.
        builder.HasIndex(x => x.StaffId, "PrimaryStaff").IsUnique()
            .HasFilter("is_primary").HasDatabaseName("ix_staff_building_assignments_primary_staff");
    }
}

internal sealed class ManagerBuildingAssignmentConfiguration : IEntityTypeConfiguration<ManagerBuildingAssignment>
{
    public void Configure(EntityTypeBuilder<ManagerBuildingAssignment> builder)
    {
        builder.ToTable("manager_building_assignments");
        builder.HasKey(x => new { x.ManagerId, x.BuildingId });
        builder.HasOne(x => x.Manager).WithMany().HasForeignKey(x => x.ManagerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Building).WithMany().HasForeignKey(x => x.BuildingId).OnDelete(DeleteBehavior.Restrict);
    }
}
