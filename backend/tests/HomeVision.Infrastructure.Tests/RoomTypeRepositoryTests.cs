using HomeVision.Domain.Planning;
using HomeVision.Infrastructure.Data;
using HomeVision.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace HomeVision.Infrastructure.Tests;

public class RoomTypeRepositoryTests
{
    // Раздел 7.4 ТЗ, площади по умолчанию согласованы отдельно
    [Theory]
    [InlineData("living", "Гостиная", 16_000_000, 3000, 18_000_000, true)]
    [InlineData("kitchenLiving", "Кухня-гостиная", 20_000_000, 3000, 26_000_000, true)]
    [InlineData("kitchenDining", "Кухня-столовая", 20_000_000, 3000, 30_000_000, true)]
    [InlineData("kitchen", "Кухня", 8_000_000, 2200, 10_000_000, true)]
    [InlineData("bedroom", "Спальня", 10_000_000, 2500, 15_000_000, true)]
    [InlineData("children", "Детская", 9_000_000, 2200, 10_000_000, true)]
    [InlineData("bathroom", "Санузел", 3_500_000, 1500, 5_000_000, false)]
    [InlineData("hallway", "Прихожая", 3_000_000, 1200, 7_000_000, false)]
    [InlineData("storage", "Кладовая", 2_000_000, 1000, 3_000_000, false)]
    [InlineData("wardrobe", "Гардеробная", 2_000_000, 1000, 6_000_000, false)]
    [InlineData("corridor", "Коридор", 0, 1000, 6_000_000, false)]
    [InlineData("hall", "Холл", 0, 1000, 14_000_000, false)]
    [InlineData("toilet", "Туалет", 1_800_000, 1200, 2_500_000, false)]
    [InlineData("boiler", "Котельная", 6_000_000, 2000, 7_000_000, true)]
    public async Task GetAll_SeededType_MatchesSpecification(
        string code, string name, long minAreaMm2, int minWidthMm, long defaultAreaMm2, bool needsWindow)
    {
        // Arrange
        await using var context = await CreateSeededContextAsync();

        // Act
        var types = await new RoomTypeRepository(context, new MemoryCache(new MemoryCacheOptions())).GetAllAsync(CancellationToken.None);

        // Assert
        var type = Assert.Single(types, t => t.Code == code);
        Assert.Equal(
            (name, minAreaMm2, minWidthMm, defaultAreaMm2, needsWindow),
            (type.Name, type.MinAreaMm2, type.MinWidthMm, type.DefaultAreaMm2, type.NeedsWindow));
    }

    [Fact]
    public async Task GetAll_SeededDatabase_ReturnsAllTypesSortedByName()
    {
        // Arrange
        await using var context = await CreateSeededContextAsync();

        // Act
        var types = await new RoomTypeRepository(context, new MemoryCache(new MemoryCacheOptions())).GetAllAsync(CancellationToken.None);

        // Assert
        Assert.Equal(14, types.Count);
        Assert.Equal(types.OrderBy(t => t.Name).Select(t => t.Code), types.Select(t => t.Code));
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task GetAll_ControlApartmentRooms_UseKnownTypes()
    {
        // Arrange
        await using var context = await CreateSeededContextAsync();
        var usedCodes = ControlApartment.Create().Floors[0].Rooms.Select(r => r.Type);

        // Act
        var types = await new RoomTypeRepository(context, new MemoryCache(new MemoryCacheOptions())).GetAllAsync(CancellationToken.None);

        // Assert
        Assert.Subset(types.Select(t => t.Code).ToHashSet(), usedCodes.ToHashSet());
    }

    private static async Task<AppDbContext> CreateSeededContextAsync()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using (var setup = new AppDbContext(options))
            await setup.Database.EnsureCreatedAsync();
        return new AppDbContext(options);
    }
}
