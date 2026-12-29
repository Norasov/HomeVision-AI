using HomeVision.Application.DTOs;
using HomeVision.Application.Generation;
using HomeVision.Domain.Entities;
using HomeVision.Domain.Geometry;
using HomeVision.Domain.Planning;
using HomeVision.Domain.Rules;

namespace HomeVision.Application.Tests.Generation;

public class PlanGeneratorTests
{
    // Больше рабочих 10 секунд: при сборе покрытия код работает в несколько раз медленнее
    private const int TimeLimitMs = 60_000;

    private static readonly IPlanRule[] Rules =
        [new BoundsRule(), new RequiredRoomsRule(), new RoomSizeRule(), new AccessRule(), new PrivacyRule(), new WindowRule()];

    // ПТ-12
    [Fact]
    public void Generate_Apartment65OnlyArea_ReturnsAtLeastTwoVariants()
    {
        // Arrange
        var brief = TestBriefs.FromArea(65);

        // Act
        var result = Generate(brief, seed: 1, new GenerationSettings { TimeLimitMs = TimeLimitMs });

        // Assert
        Assert.Equal(GenerationRunStatus.Success, result.Status);
        Assert.InRange(result.Variants.Count, 2, 3);
        Assert.True(brief.IsAssumed);
    }

    // ПТ-13, ПВ-06: число потоков не влияет на ответ
    [Theory]
    [InlineData(1)]
    [InlineData(8)]
    public void Generate_SameSeed_ReturnsSamePlans(int parallelism)
    {
        // Arrange
        var brief = TestBriefs.FromArea(65);
        var expected = Generate(brief, seed: 8412093345120);

        // Act
        var actual = Generate(brief, seed: 8412093345120, new GenerationSettings { MaxAttempts = 1000, TimeLimitMs = TimeLimitMs, Parallelism = parallelism });

        // Assert
        Assert.NotEmpty(actual.Variants);
        Assert.Equal(expected.Variants.Select(Describe), actual.Variants.Select(Describe));
        Assert.Equal(expected.Rejections, actual.Rejections);
    }

    [Fact]
    public void Generate_DifferentSeeds_ReturnsDifferentPlans()
    {
        // Arrange
        var brief = TestBriefs.FromArea(65);

        // Act
        var first = Generate(brief, seed: 1);
        var second = Generate(brief, seed: 2);

        // Assert
        Assert.NotEqual(first.Variants.Select(Describe), second.Variants.Select(Describe));
    }

    // Комнаты по умолчанию помещаются при любой стороне входа, и каждый план проходит все проверки
    [Theory]
    [InlineData(40, Side.South)]
    [InlineData(55, Side.South)]
    [InlineData(55, Side.North)]
    [InlineData(65, Side.East)]
    [InlineData(65, Side.West)]
    [InlineData(75, Side.South)]
    [InlineData(76, Side.South)]
    [InlineData(90, Side.East)]
    [InlineData(120, Side.North)]
    [InlineData(300, Side.South)]
    public void Generate_DefaultRooms_ReturnsPlansPassingAllRules(int areaM2, Side entrance)
    {
        // Arrange
        var brief = TestBriefs.FromArea(areaM2, entrance);

        // Act
        var result = Generate(brief, seed: 7);

        // Assert
        Assert.Equal(GenerationRunStatus.Success, result.Status);
        Assert.All(result.Variants, plan =>
        {
            Assert.All(Rules, rule => Assert.Empty(rule.Check(plan, brief)));
            var floor = plan.Floors[0];
            var areas = AreaCalculator.CalculateArea(floor).Value;
            Assert.Equal(brief.AreaMm2, areas.TotalMm2);
            var entranceDoor = floor.Openings.Single(o => o.WidthMm == 1000);
            var wall = floor.Walls.Single(w => w.Id == entranceDoor.WallId);
            Assert.Equal(entrance, WallNeighbors.FindOuterSide(areas, wall));
        });
    }

    // Если второму санузлу не хватило места, план всё равно есть, а у единственного санузла нет номера
    [Theory]
    [InlineData(65, new[] { "Санузел 1", "Санузел 2" })]
    [InlineData(44, new[] { "Санузел" })]
    public void Generate_FourResidents_AddsSecondBathroomWhenItFits(int areaM2, string[] expected)
    {
        // Arrange
        var brief = TestBriefs.CreateDefault(areaM2, residents: 4);

        // Act
        var result = Generate(brief, seed: 1);

        // Assert
        Assert.NotEmpty(result.Variants);
        Assert.All(result.Variants, plan => Assert.Equal(
            expected, plan.Floors[0].Rooms.Where(r => r.Type == "bathroom").Select(r => r.Name).Order()));
    }

    [Fact]
    public void Generate_ApartmentWithToilet_ReturnsPlansPassingAllRules()
    {
        // Arrange
        var brief = TestBriefs.FromArea(
            65, Side.South, TestBriefs.Room("kitchenLiving"), TestBriefs.Room("bedroom", 2), TestBriefs.Room("bathroom"),
            TestBriefs.Room("toilet"), TestBriefs.Room("hallway"));

        // Act
        var result = Generate(brief, seed: 1, new GenerationSettings { TimeLimitMs = TimeLimitMs });

        // Assert
        Assert.NotEmpty(result.Variants);
        Assert.All(result.Variants, plan => Assert.All(Rules, rule => Assert.Empty(rule.Check(plan, brief))));
    }

    [Fact]
    public void Generate_Apartment65_FirstVariantHasBedroomsBehindHallway()
    {
        // Arrange
        var brief = TestBriefs.FromArea(65);

        // Act
        var plan = Generate(brief, seed: 1).Variants[0];

        // Assert
        var floor = plan.Floors[0];
        var areas = AreaCalculator.CalculateArea(floor).Value;
        var doors = floor.Openings.Where(o => o.Type == OpeningType.Door)
            .Select(o => WallNeighbors.Find(areas, floor.Walls.First(w => w.Id == o.WallId)))
            .Select(sides => string.Join('-', new[] { sides.First?.Type, sides.Second?.Type }.Order()));
        Assert.Equal(2, doors.Count(d => d == "bedroom-hallway"));
    }

    [Fact]
    public void Generate_CustomRooms_NumbersRoomsOfSameType()
    {
        // Arrange
        var brief = TestBriefs.FromArea(
            85, Side.South,
            TestBriefs.Room("living"), TestBriefs.Room("kitchen"), TestBriefs.Room("hallway"),
            TestBriefs.Room("bedroom"), TestBriefs.Room("children"),
            TestBriefs.Room("bathroom", 2), TestBriefs.Room("storage"));

        // Act
        var result = Generate(brief, seed: 3);

        // Assert
        Assert.Equal(GenerationRunStatus.Success, result.Status);
        Assert.Equal(
            ["Гостиная", "Детская", "Кладовая", "Кухня", "Прихожая", "Санузел 1", "Санузел 2", "Спальня"],
            result.Variants[0].Floors[0].Rooms.Select(r => r.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Generate_OptionalRoomDoesNotFit_ReturnsPlansWithoutIt()
    {
        // Arrange: минимумы обязательных комнат занимают 36,5 из 45 м², вторая спальня требует ещё 10
        var brief = TestBriefs.FromArea(
            45, Side.South,
            TestBriefs.Room("kitchenLiving"), TestBriefs.Room("bedroom"), TestBriefs.Room("bathroom"),
            TestBriefs.Room("hallway"), TestBriefs.Room("children", required: false));

        // Act
        var result = Generate(brief, seed: 1);

        // Assert
        Assert.Equal(GenerationRunStatus.Success, result.Status);
        Assert.All(result.Variants, p => Assert.DoesNotContain(p.Floors[0].Rooms, r => r.Type == "children"));
    }

    [Fact]
    public void Generate_OptionalRoomFits_PrefersPlansWithIt()
    {
        // Arrange
        var brief = TestBriefs.FromArea(
            65, Side.South,
            TestBriefs.Room("kitchenLiving"), TestBriefs.Room("bedroom"), TestBriefs.Room("bathroom"),
            TestBriefs.Room("hallway"), TestBriefs.Room("children", required: false));

        // Act
        var result = Generate(brief, seed: 1);

        // Assert
        Assert.Contains(result.Variants[0].Floors[0].Rooms, r => r.Type == "children");
    }

    [Fact]
    public void Generate_ProvenContradiction_ReturnsConflictWithoutAttempts()
    {
        // Arrange
        var brief = TestBriefs.FromArea(65, Side.South, TestBriefs.Room("kitchenLiving", 1, 70));

        // Act
        var result = Generate(brief, seed: 1);

        // Assert
        Assert.Equal((GenerationRunStatus.Conflict, 0), (result.Status, result.Attempts));
        Assert.Single(result.Conflicts);
        Assert.Empty(result.Variants);
    }

    [Fact]
    public void Generate_NothingFits_ReturnsNotFoundWithReasons()
    {
        // Arrange: по площади комнаты помещаются, но в полосу шириной 3 м их не расставить
        var brief = TestBriefs.Create(new ApartmentDto { WidthMm = 20_000, LengthMm = 3_000 });

        // Act
        var result = Generate(brief, seed: 1);

        // Assert
        Assert.Equal(GenerationRunStatus.NotFound, result.Status);
        Assert.False(result.IsInterrupted);
        Assert.Equal(result.Attempts, result.Rejections.Sum(r => r.Count));
        Assert.True(result.Attempts > 0);
    }

    [Fact]
    public void Generate_RoomsWithoutHallway_ReturnsNotFound()
    {
        // Arrange: в шаблонах вход всегда через прихожую
        var brief = TestBriefs.FromArea(65, Side.South, TestBriefs.Room("kitchenLiving"));

        // Act
        var result = Generate(brief, seed: 1);

        // Assert
        Assert.Equal((GenerationRunStatus.NotFound, 0), (result.Status, result.Attempts));
    }

    // ПВ-02
    [Fact]
    public void Generate_TimeLimitReached_ReturnsInterruptedNotFound()
    {
        // Arrange
        var settings = new GenerationSettings { TimeLimitMs = 50, MaxAttempts = 100_000_000 };

        // Act
        var result = Generate(TestBriefs.FromArea(65), seed: 1, settings);

        // Assert
        Assert.Equal((GenerationRunStatus.NotFound, true), (result.Status, result.IsInterrupted));
        Assert.Empty(result.Variants);
    }

    [Fact]
    public void Generate_CancelledByClient_Throws()
    {
        // Arrange
        var generator = new PlanGenerator([new TemplateLayoutStrategy()], Rules, new GenerationSettings());

        // Act
        var exception = Record.Exception(
            () => generator.Generate(TestBriefs.FromArea(65), 1, new CancellationToken(canceled: true)));

        // Assert
        Assert.IsAssignableFrom<OperationCanceledException>(exception);
    }

    // Окна 1,8 × 1,5 м хватает на 21,6 м² пола. Если окна разрешены на одной стороне, оба стоят на одной стене
    [Theory]
    [InlineData(Side.North, Side.East, Side.West)]
    [InlineData(Side.North)]
    public void Generate_BigKitchenLiving_HasSecondWindow(params Side[] windowSides)
    {
        // Arrange
        var brief = TestBriefs.Create(new ApartmentDto { TotalAreaM2 = 65, WindowSides = [.. windowSides] },
            TestBriefs.Room("kitchenLiving", areaM2: 30), TestBriefs.Room("bedroom", areaM2: 15),
            TestBriefs.Room("hallway"), TestBriefs.Room("bathroom"));

        // Act
        var result = Generate(brief, seed: 1);

        // Assert
        Assert.NotEmpty(result.Variants);
        Assert.All(result.Variants, plan =>
        {
            Assert.All(Rules, rule => Assert.Empty(rule.Check(plan, brief)));
            Assert.Contains(plan.Floors[0].Rooms, r => CountWindows(plan.Floors[0], r) == 2);
            AssertWindowsMatchArea(plan);
        });
    }

    // У городской квартиры окна обычно на одной или двух сторонах, а вход бывает с любой
    [Theory]
    [InlineData(60, Side.South, Side.North)]
    [InlineData(65, Side.South, Side.North)]
    [InlineData(65, Side.South, Side.East)]
    [InlineData(65, Side.East, Side.West)]
    [InlineData(65, Side.South, Side.North, Side.East)]
    [InlineData(75, Side.South, Side.South)]
    [InlineData(85, Side.South, Side.North)]
    [InlineData(65, Side.South, Side.West)]
    [InlineData(85, Side.South, Side.East, Side.West)]
    public void Generate_FewWindowSides_ReturnsPlansPassingAllRules(int areaM2, Side entrance, params Side[] windowSides)
    {
        // Arrange
        var brief = TestBriefs.Create(
            new ApartmentDto { TotalAreaM2 = areaM2, EntranceSide = entrance, WindowSides = [.. windowSides] });

        // Act
        var result = Generate(brief, seed: 1);

        // Assert
        Assert.NotEmpty(result.Variants);
        Assert.All(result.Variants, plan => Assert.All(Rules, rule => Assert.Empty(rule.Check(plan, brief))));
    }

    /// <summary>В комнате до 21,6 м² одно окно, в большей — два. На кухне второе окно может уступить место двери на террасу.</summary>
    internal static void AssertWindowsMatchArea(Plan plan) => Assert.All(plan.Floors, floor =>
        Assert.All(AreaCalculator.CalculateArea(floor).Value.Rooms.Where(r => CountWindows(floor, r.Room) > 0), r =>
        {
            var windows = CountWindows(floor, r.Room);
            var hasTerraceDoor = r.Room.Type == "kitchenDining" && CountOuterOpenings(floor, r.Room, OpeningType.Door) > 0;
            if (r.AreaMm2 <= 21_600_000)
                Assert.Equal(1, windows);
            else
                Assert.InRange(windows, hasTerraceDoor ? 1 : 2, 2);
        }));

    private static int CountWindows(Floor floor, Room room) => CountOuterOpenings(floor, room, OpeningType.Window);

    private static int CountOuterOpenings(Floor floor, Room room, OpeningType type)
    {
        var areas = AreaCalculator.CalculateArea(floor).Value;
        return floor.Openings.Count(o => o.Type == type
            && WallNeighbors.FindOuterSide(areas, floor.Walls.First(w => w.Id == o.WallId)) is not null
            && WallNeighbors.Find(areas, floor.Walls.First(w => w.Id == o.WallId)) is var (first, second) && (first ?? second) == room);
    }

    private static GenerationResult Generate(Brief brief, long seed, GenerationSettings? settings = null) =>
        new PlanGenerator([new TemplateLayoutStrategy()], Rules, settings ?? new GenerationSettings { MaxAttempts = 1000, TimeLimitMs = TimeLimitMs })
            .Generate(brief, seed, CancellationToken.None);

    /// <summary>Полное содержимое плана одной строкой: стены, проёмы и помещения.</summary>
    private static string Describe(Plan plan) => string.Join('\n', plan.Floors.SelectMany(f =>
        f.Walls.Select(w => w.ToString())
            .Concat(f.Openings.Select(o => o.ToString()))
            .Concat(f.Rooms.Select(r => r.ToString()))));
}
