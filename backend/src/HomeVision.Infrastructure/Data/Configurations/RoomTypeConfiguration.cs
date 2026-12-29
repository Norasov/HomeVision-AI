using HomeVision.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HomeVision.Infrastructure.Data.Configurations;

public class RoomTypeConfiguration : IEntityTypeConfiguration<RoomType>
{
    private const long SquareMeter = 1_000_000;

    public void Configure(EntityTypeBuilder<RoomType> entity)
    {
        entity.ToTable("room_types");
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => x.Code).IsUnique();

        // Попадает в миграцию (БД-09). Id постоянные, иначе каждая миграция пересоздавала бы строки
        entity.HasData(
            Create(1, "living", "Гостиная", 16 * SquareMeter, 3000, 18 * SquareMeter, needsWindow: true),
            Create(2, "kitchenLiving", "Кухня-гостиная", 20 * SquareMeter, 3000, 26 * SquareMeter, needsWindow: true),
            Create(3, "kitchenDining", "Кухня-столовая", 20 * SquareMeter, 3000, 30 * SquareMeter, needsWindow: true),
            Create(4, "kitchen", "Кухня", 8 * SquareMeter, 2200, 10 * SquareMeter, needsWindow: true),
            Create(5, "bedroom", "Спальня", 10 * SquareMeter, 2500, 15 * SquareMeter, needsWindow: true),
            Create(6, "children", "Детская", 9 * SquareMeter, 2200, 10 * SquareMeter, needsWindow: true),
            Create(7, "bathroom", "Санузел", 3_500_000, 1500, 5 * SquareMeter, needsWindow: false),
            Create(8, "hallway", "Прихожая", 3 * SquareMeter, 1200, 7 * SquareMeter, needsWindow: false),
            Create(9, "storage", "Кладовая", 2 * SquareMeter, 1000, 3 * SquareMeter, needsWindow: false),
            Create(10, "wardrobe", "Гардеробная", 2 * SquareMeter, 1000, 6 * SquareMeter, needsWindow: false),
            Create(11, "corridor", "Коридор", 0, 1000, 6 * SquareMeter, needsWindow: false),
            Create(12, "hall", "Холл", 0, 1000, 14 * SquareMeter, needsWindow: false),
            Create(13, "toilet", "Туалет", 1_800_000, 1200, 2_500_000, needsWindow: false),
            Create(14, "boiler", "Котельная", 6 * SquareMeter, 2000, 7 * SquareMeter, needsWindow: true));
    }

    private static RoomType Create(
        int number, string code, string name, long minAreaMm2, int minWidthMm, long defaultAreaMm2, bool needsWindow) => new()
        {
            Id = new Guid($"00000000-0000-0000-0000-{number:D12}"),
            Code = code,
            Name = name,
            MinAreaMm2 = minAreaMm2,
            MinWidthMm = minWidthMm,
            DefaultAreaMm2 = defaultAreaMm2,
            NeedsWindow = needsWindow
        };
}
