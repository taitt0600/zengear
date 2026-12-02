using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using ZenGear.Data.Common;
using ZenGear.Data.Entities.Audit;
using ZenGear.Data.Entities.Catalog;
using ZenGear.Data.Entities.Geography;
using ZenGear.Data.Entities.Identity;
using ZenGear.Data.Entities.Locations;

namespace ZenGear.Data;

public class ZenGearDbContext : DbContext
{
    public ZenGearDbContext(DbContextOptions<ZenGearDbContext> options) : base(options)
    {
    }

    /// <summary>For a derived context (tests) with its own options type.</summary>
    protected ZenGearDbContext(DbContextOptions options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();

    public DbSet<StaffProfile> StaffProfiles => Set<StaffProfile>();

    public DbSet<Role> Roles => Set<Role>();

    public DbSet<Permission> Permissions => Set<Permission>();

    public DbSet<UserRole> UserRoles => Set<UserRole>();

    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();

    public DbSet<RoleManageableRole> RoleManageableRoles => Set<RoleManageableRole>();

    public DbSet<Country> Countries => Set<Country>();

    public DbSet<Province> Provinces => Set<Province>();

    public DbSet<Ward> Wards => Set<Ward>();

    public DbSet<BusinessLocation> BusinessLocations => Set<BusinessLocation>();

    public DbSet<Brand> Brands => Set<Brand>();

    public DbSet<ProductSeries> ProductSeries => Set<ProductSeries>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<ActivityEvent> ActivityEvents => Set<ActivityEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ZenGearDbContext).Assembly);
        ApplyXminConcurrency(modelBuilder);
        ApplyEnumStoredValues(modelBuilder);
    }

    /// <summary>
    /// Every enum property is stored as the value of its <c>[JsonStringEnumMemberName]</c>
    /// (<see cref="AttributeEnumConverter{TEnum}"/>), the same value the JSON carries.
    /// </summary>
    private static void ApplyEnumStoredValues(ModelBuilder modelBuilder)
    {
        foreach (var property in modelBuilder.Model.GetEntityTypes().SelectMany(e => e.GetProperties()))
        {
            var enumType = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
            if (!enumType.IsEnum || property.GetValueConverter() is not null)
            {
                continue;
            }

            var converterType = typeof(AttributeEnumConverter<>).MakeGenericType(enumType);
            property.SetValueConverter((ValueConverter)Activator.CreateInstance(converterType)!);
        }
    }

    /// <summary>
    /// Every aggregate root uses <c>xmin</c> as its concurrency token; the column name is set
    /// explicitly so the snake_case convention does not rename it to <c>version</c>.
    /// </summary>
    private static void ApplyXminConcurrency(ModelBuilder modelBuilder)
    {
        var aggregateRoots = modelBuilder.Model.GetEntityTypes()
            .Select(entityType => entityType.ClrType)
            .Where(typeof(IAggregateRoot).IsAssignableFrom)
            .ToList();

        foreach (var clrType in aggregateRoots)
        {
            modelBuilder.Entity(clrType)
                .Property(nameof(IAggregateRoot.Version))
                .IsRowVersion()
                .HasColumnName("xmin")
                .HasColumnType("xid");
        }
    }
}
