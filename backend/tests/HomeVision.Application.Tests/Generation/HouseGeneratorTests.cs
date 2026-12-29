using HomeVision.Application.DTOs;
using HomeVision.Application.Generation;
using HomeVision.Domain.Entities;
using HomeVision.Domain.Geometry;
using HomeVision.Domain.Planning;
using HomeVision.Domain.Rules;

namespace HomeVision.Application.Tests.Generation;

public class HouseGeneratorTests
{
    private static readonly IPlanRule[] Rules =
    [
        new BoundsRule(), new RequiredRoomsRule(), new RoomSizeRule(), new AccessRule(), new PrivacyRule(),
        new WindowRule(), new StairsRule(), new SiteAccessRule(), new HouseMarginRule()
    ];

    // ПТ-26 для каждой стороны улицы
    [Theory]
    [InlineData(Side.South)]
    [InlineData(Side.North)]
    [InlineData(Side.East)]
    [InlineData(Side.West)]
    public void Generate_ControlHouse_ReturnsPlansPassingAllRules(Side street)
    {
        // Arrange
        var brief = TestBriefs.CreateHouse(TestBriefs.ControlHouse(street));

        // Act
        var result = Generate(brief, seed: 1);

        // Assert
        Assert.Equal(GenerationRunStatus.Success, result.Status);
        Assert.All(result.Variants, plan =>
        {
            Assert.All(Rules, rule => Assert.Empty(rule.Check(plan, brief)));
            Assert.Equal(["Спальня 1"], plan.Floors[0].Rooms.Where(r => r.Type == "bedroom").Select(r => r.Name));

            // В лестницу помещается прямоугольник 2 × 4 м
            var (left, top, right, bottom) = AreaCalculator.CalculateArea(plan.Floors[1]).Value
                .Rooms.Single(r => r.Room.Type == "stairs").Contour.Bounds;
            Assert.True(Math.Min(right - left, bottom - top) >= 2_000 && Math.Max(right - left, bottom - top) >= 4_000);

            // Гостиная у входа: дверь ведёт в неё прямо из прихожей
            var floor = plan.Floors[0];
            var areas = AreaCalculator.CalculateArea(floor).Value;
            Assert.Contains(floor.Openings.Where(o => o.Type == OpeningType.Door), door =>
            {
                var (first, second) = WallNeighbors.Find(areas, floor.Walls.First(w => w.Id == door.WallId));
                return new[] { first?.Type, second?.Type }.Order().SequenceEqual(["hallway", "living"]);
            });
        });
    }

    [Theory]
    [InlineData(1, 120)]
    [InlineData(2, 200)]
    public void Generate_HouseWithToiletAndBoiler_ReturnsPlansPassingAllRules(int floors, int areaM2)
    {
        // Arrange
        var control = TestBriefs.ControlHouse();
        var brief = TestBriefs.CreateHouse(new BriefDto
        {
            Site = control.Site,
            House = new HouseDto { Floors = floors, TotalAreaM2 = areaM2 },
            Rooms =
            [
                TestBriefs.HouseRoom("living"), TestBriefs.HouseRoom("kitchenDining"), TestBriefs.HouseRoom("bedroom", count: 3),
                TestBriefs.HouseRoom("bathroom", floor: floors), TestBriefs.HouseRoom("toilet"), TestBriefs.HouseRoom("boiler")
            ]
        });

        // Act
        var result = Generate(brief, seed: 1, maxAttempts: new GenerationSettings().MaxAttempts);

        // Assert
        Assert.NotEmpty(result.Variants);
        Assert.All(result.Variants, plan => Assert.All(Rules, rule => Assert.Empty(rule.Check(plan, brief))));
    }

    [Fact]
    public void Generate_ControlHouse_BigRoomsHaveSecondWindow()
    {
        // Arrange
        var brief = TestBriefs.CreateHouse(TestBriefs.ControlHouse());

        // Act
        var result = Generate(brief, seed: 1);

        // Assert
        Assert.NotEmpty(result.Variants);
        Assert.All(result.Variants, PlanGeneratorTests.AssertWindowsMatchArea);
    }

    [Fact]
    public void Generate_ControlHouse_PlacesAllOptionalObjects()
    {
        // Arrange: приложение Б доказывает, что на участке хватает места всему
        var brief = TestBriefs.CreateHouse(TestBriefs.ControlHouse());

        // Act
        var plan = Generate(brief, seed: 1, maxAttempts: new GenerationSettings().MaxAttempts).Variants[0];

        // Assert
        Assert.Empty(plan.Site!.Unmet);
        Assert.Equal(5, plan.Site.Objects.Count);
        Assert.True(SiteGeometry.GetGardenMm2(plan) > 0);

        // На террасу выходит дверь кухни-столовой
        var floor = plan.Floors[0];
        var areas = AreaCalculator.CalculateArea(floor).Value;
        var terrace = plan.Site.Objects.Single(o => o.Type == SiteObjectType.Terrace).Area;
        Assert.Contains(floor.Openings.Where(o => o.Type == OpeningType.Door), door =>
        {
            var (first, second) = WallNeighbors.Find(areas, floor.Walls.First(w => w.Id == door.WallId));
            var place = SiteGeometry.GetOpening(floor, door).Move(plan.HouseOffset!.Value.X, plan.HouseOffset.Value.Y);
            return (first is null || second is null) && (first ?? second)!.Type == "kitchenDining"
                && place.Expand(1).Overlaps(terrace);
        });
    }

    [Theory]
    [InlineData(Side.South)]
    [InlineData(Side.North)]
    [InlineData(Side.East)]
    [InlineData(Side.West)]
    public void Generate_NoObjects_PutsHouseFiveMetresFromStreet(Side street)
    {
        // Arrange
        var control = TestBriefs.ControlHouse(street);
        var brief = TestBriefs.CreateHouse(new BriefDto { Site = control.Site, House = control.House, Rooms = control.Rooms });

        // Act
        var result = Generate(brief, seed: 1);

        // Assert: место ищется с шагом 0,5 м
        Assert.NotEmpty(result.Variants);
        Assert.All(result.Variants, plan => Assert.InRange(GetYards(plan).Front, 4_750, 5_250));
    }

    [Theory]
    [InlineData(Side.South)]
    [InlineData(Side.North)]
    [InlineData(Side.East)]
    [InlineData(Side.West)]
    public void Generate_ControlHouse_LeavesGardenBehindHouse(Side street)
    {
        // Arrange
        var brief = TestBriefs.CreateHouse(TestBriefs.ControlHouse(street));

        // Act
        var result = Generate(brief, seed: 1);

        // Assert
        Assert.NotEmpty(result.Variants);
        Assert.All(result.Variants, plan => Assert.True(GetYards(plan).Back > GetYards(plan).Front, GetYards(plan).ToString()));
    }

    [Fact]
    public void Generate_WideHouseWithCanopy_KeepsCanopyAwayFromWindows()
    {
        // Arrange: дом шириной 13 м на участке 20 м, места между домом и навесом хватает, если прижать их к разным границам
        var brief = TestBriefs.CreateHouse(new BriefDto
        {
            Site = new SiteDto { WidthMm = 20_000, LengthMm = 30_000 },
            House = new HouseDto { TotalAreaM2 = 115 },
            Outdoor = new OutdoorDto { CanopySpaces = new SpacesDto { Value = 1 } }
        });

        // Act
        var result = Generate(brief, seed: 1);

        // Assert
        Assert.NotEmpty(result.Variants);
        Assert.All(result.Variants, plan =>
        {
            var canopy = plan.Site!.Objects.Single(o => o.Type == SiteObjectType.Canopy).Area;
            Assert.False(canopy.Expand(2_000).Overlaps(SiteGeometry.GetHouse(plan)), $"{canopy} {SiteGeometry.GetHouse(plan)}");
        });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(8)]
    public void Generate_SameSeed_ReturnsSameHouse(int parallelism)
    {
        // Arrange
        var brief = TestBriefs.CreateHouse(TestBriefs.ControlHouse());
        var expected = Generate(brief, seed: 77, maxAttempts: 600);

        // Act
        var actual = Generate(brief, seed: 77, parallelism, maxAttempts: 600);

        // Assert
        Assert.NotEmpty(actual.Variants);
        Assert.Equal(expected.Variants.Select(Describe), actual.Variants.Select(Describe));
        Assert.Equal(expected.Rejections, actual.Rejections);
    }

    [Theory]
    [InlineData(1, null)]
    [InlineData(2, null)]
    [InlineData(1, 100)]
    [InlineData(2, 160)]
    [InlineData(2, 300)]
    public void Generate_DefaultRooms_ReturnsHouse(int floors, int? areaM2)
    {
        // Arrange
        var brief = TestBriefs.CreateHouse(new BriefDto
        {
            Site = new SiteDto { AreaM2 = 800 },
            House = new HouseDto { Floors = floors, TotalAreaM2 = areaM2 }
        });

        // Act
        var result = Generate(brief, seed: 5);

        // Assert
        Assert.Equal(GenerationRunStatus.Success, result.Status);
        Assert.All(result.Variants, plan => Assert.All(Rules, rule => Assert.Empty(rule.Check(plan, brief))));
        Assert.All(result.Variants, plan => Assert.Equal(floors, plan.Floors.Count));
        Assert.All(result.Variants, plan => Assert.Empty(plan.Site!.Objects));
    }

    [Theory]
    [InlineData(false, GenerationRunStatus.Success)]
    [InlineData(true, GenerationRunStatus.NotFound)]
    public void Generate_NoPlaceForPool_DependsOnRequired(bool isRequired, GenerationRunStatus expected)
    {
        // Arrange: по площади бассейн помещается, но полосы шириной 7 м рядом с домом нет
        var brief = TestBriefs.CreateHouse(new BriefDto
        {
            Site = new SiteDto { WidthMm = 16_000, LengthMm = 16_000 },
            House = new HouseDto { WidthMm = 10_000, LengthMm = 10_000 },
            Outdoor = new OutdoorDto { Pool = new SizedObjectDto { Required = isRequired } }
        });

        // Act
        var result = Generate(brief, seed: 1);

        // Assert
        Assert.Equal(expected, result.Status);
        Assert.All(result.Variants, plan => Assert.Equal([SiteObjectType.Pool], plan.Site!.Unmet));
    }

    [Fact]
    public void Generate_OnlyBedroomsWithoutCommonRooms_StillConnectsFloors()
    {
        // Arrange: прихожую, холл и лестницу добавляет сервер
        var brief = TestBriefs.CreateHouse(new BriefDto
        {
            Site = new SiteDto { AreaM2 = 600 },
            House = new HouseDto { Floors = 2, TotalAreaM2 = 140 },
            Rooms = [TestBriefs.HouseRoom("living"), TestBriefs.HouseRoom("bathroom"), TestBriefs.HouseRoom("bedroom", floor: 2, count: 2)]
        });

        // Act
        var result = Generate(brief, seed: 1);

        // Assert
        Assert.Equal(GenerationRunStatus.Success, result.Status);
    }

    /// <summary>Расстояния от дома до улицы и до задней границы.</summary>
    private static (int Front, int Back) GetYards(Plan plan)
    {
        var (house, site) = (SiteGeometry.GetHouse(plan), plan.Site!);
        var (top, bottom) = (house.Y, site.LengthMm - house.Bottom);
        var (left, right) = (house.X, site.WidthMm - house.Right);
        return site.EntranceSide switch
        {
            Side.South => (bottom, top),
            Side.North => (top, bottom),
            Side.East => (right, left),
            _ => (left, right)
        };
    }

    // Предел времени здесь больше обычного: на загруженном компьютере он не должен менять результат тестов
    private static GenerationResult Generate(Brief brief, long seed, int parallelism = 4, int maxAttempts = 1000) =>
        new PlanGenerator(
            [new TemplateLayoutStrategy(), new SlicingLayoutStrategy()], Rules,
            new GenerationSettings { Parallelism = parallelism, MaxAttempts = maxAttempts, TimeLimitMs = 60_000 })
            .Generate(brief, seed, CancellationToken.None);

    private static string Describe(Plan plan) => string.Join('\n', plan.Floors.SelectMany(f =>
        f.Walls.Select(w => w.ToString())
            .Concat(f.Openings.Select(o => o.ToString()))
            .Concat(f.Rooms.Select(r => r.ToString())))
        .Concat(plan.Site!.Objects.Select(o => o.ToString()))
        .Append(plan.HouseOffset.ToString()!));
}
