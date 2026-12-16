using MBHMS.Domain.Common;
using MBHMS.Domain.Entities;
using MBHMS.Infrastructure.Persistence;
using MBHMS.Infrastructure.Persistence.Interceptors;
using MBHMS.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MBHMS.UnitTests.Infrastructure;

public class AppDbContextTests
{
    private readonly IDateTimeProvider _dateTimeProvider;

    public AppDbContextTests()
    {
        _dateTimeProvider = new DateTimeProvider();
    }

    [Fact]
    public void Building_ShouldInheritFromAuditableEntity_AndImplementISoftDeletable()
    {
        var building = new Building
        {
            Name = "Dãy A - Khu ĐHQG",
            Address = "Khu phố 6, P. Linh Trung, TP. Thủ Đức",
            TotalRooms = 24,
            ManagerId = Guid.NewGuid()
        };

        Assert.IsAssignableFrom<AuditableEntity>(building);
        Assert.IsAssignableFrom<ISoftDeletable>(building);
        Assert.IsAssignableFrom<BaseEntity>(building);
        Assert.NotEqual(Guid.Empty, building.Id);
        Assert.False(building.IsDeleted);
        Assert.Null(building.DeletedAt);
        Assert.Null(building.DeletedBy);
    }

    [Fact]
    public void BuildingConfiguration_ShouldConfigurePascalCaseTableAndConstraintsProperly()
    {
        var builder = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=dummy_test;Username=postgres;Password=postgres");

        var interceptor = new AuditableEntitySaveChangesInterceptor(_dateTimeProvider);

        using var context = new AppDbContext(builder.Options, interceptor);
        var entityType = context.Model.FindEntityType(typeof(Building));

        Assert.NotNull(entityType);
        Assert.Equal("Buildings", entityType.GetTableName());

        var nameProperty = entityType.FindProperty(nameof(Building.Name));
        Assert.NotNull(nameProperty);
        Assert.False(nameProperty.IsNullable);
        Assert.Equal(100, nameProperty.GetMaxLength());

        var addressProperty = entityType.FindProperty(nameof(Building.Address));
        Assert.NotNull(addressProperty);
        Assert.False(addressProperty.IsNullable);
        Assert.Equal(255, addressProperty.GetMaxLength());

        var managerIdProperty = entityType.FindProperty(nameof(Building.ManagerId));
        Assert.NotNull(managerIdProperty);
        Assert.False(managerIdProperty.IsNullable);

        var isDeletedProperty = entityType.FindProperty(nameof(Building.IsDeleted));
        Assert.NotNull(isDeletedProperty);
        Assert.False((bool)isDeletedProperty.GetDefaultValue()!);
    }

    [Fact]
    public void AuditableEntitySaveChangesInterceptor_ShouldSetUtc7OffsetOnAuditProperties()
    {
        var interceptor = new AuditableEntitySaveChangesInterceptor(_dateTimeProvider);

        var builder = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=dummy_test;Username=postgres;Password=postgres");

        using var context = new AppDbContext(builder.Options, interceptor);

        var building = new Building
        {
            Name = "Dãy B",
            Address = "Làng Đại Học Thủ Đức",
            TotalRooms = 18,
            ManagerId = Guid.NewGuid()
        };

        context.Buildings.Add(building);

        interceptor.UpdateEntities(context);

        Assert.False(building.IsDeleted);
        Assert.True(building.CreatedAt > DateTimeOffset.MinValue);
        Assert.Equal(TimeSpan.FromHours(7), building.CreatedAt.Offset);
        Assert.Equal(building.CreatedAt, building.UpdatedAt);

        var nowOffset = _dateTimeProvider.NowOffset;
        Assert.True(Math.Abs((nowOffset - building.CreatedAt).TotalSeconds) < 5);
    }

    [Fact]
    public void AuditableEntitySaveChangesInterceptor_SoftDelete_ShouldSetIsDeletedAndDeletedAt()
    {
        var interceptor = new AuditableEntitySaveChangesInterceptor(_dateTimeProvider);

        var builder = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=dummy_test;Username=postgres;Password=postgres");

        using var context = new AppDbContext(builder.Options, interceptor);

        var building = new Building
        {
            Name = "Dãy C",
            Address = "Thủ Đức",
            TotalRooms = 10,
            ManagerId = Guid.NewGuid()
        };

        context.Buildings.Add(building);
        context.Entry(building).State = EntityState.Unchanged;

        context.Buildings.Remove(building);
        Assert.Equal(EntityState.Deleted, context.Entry(building).State);

        interceptor.UpdateEntities(context);

        Assert.Equal(EntityState.Modified, context.Entry(building).State);
        Assert.True(building.IsDeleted);
        Assert.NotNull(building.DeletedAt);
        Assert.Equal(TimeSpan.FromHours(7), building.DeletedAt.Value.Offset);
        Assert.True(Math.Abs((_dateTimeProvider.NowOffset - building.DeletedAt.Value).TotalSeconds) < 5);
    }
}
