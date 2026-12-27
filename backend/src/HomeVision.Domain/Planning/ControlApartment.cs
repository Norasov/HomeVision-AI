namespace HomeVision.Domain.Planning;

/// <summary>
/// Контрольная квартира 65 м² из приложения А технического задания.
/// Здесь только желаемые площади. Фактические вычисляет AreaCalculator.
/// </summary>
public static class ControlApartment
{
    private const int HeightMm = 2800;
    private const int DoorHeightMm = 2100;
    private const int WindowHeightMm = 1500;
    private const int WindowSillMm = 900;
    private const long SquareMeter = 1_000_000;

    public static Plan Create()
    {
        var n1 = new Node("N1", -150, -150);
        var n2 = new Node("N2", 4075, -150);
        var n3 = new Node("N3", 6475, -150);
        var n4 = new Node("N4", 10150, -150);
        var n5 = new Node("N5", 4075, 4425);
        var n6 = new Node("N6", 6475, 4425);
        var n7 = new Node("N7", 7625, 4425);
        var n8 = new Node("N8", 10150, 4425);
        var n9 = new Node("N9", -150, 6650);
        var n10 = new Node("N10", 4075, 6650);
        var n11 = new Node("N11", 7625, 6650);
        var n12 = new Node("N12", 10150, 6650);

        Wall[] walls =
        [
            External("W1", n1, n2),
            External("W2", n2, n3),
            External("W3", n3, n4),
            External("W4", n9, n10),
            External("W5", n10, n11),
            External("W6", n11, n12),
            Partition("W7", n5, n6),
            Partition("W8", n6, n7),
            Partition("W9", n7, n8),
            External("W10", n4, n8),
            External("W11", n8, n12),
            External("W12", n1, n9),
            Partition("W13", n2, n5),
            Partition("W14", n5, n10),
            Partition("W15", n3, n6),
            Partition("W16", n7, n11)
        ];

        Opening[] openings =
        [
            Door("D1", "W5", 1275, 1000),       // входная
            Door("D2", "W14", 675, 900),        // кухня-гостиная
            Door("D3", "W7", 825, 800),         // детская
            Door("D4", "W8", 175, 800),         // спальня родителей
            Door("D5", "W16", 775, 800),        // санузел
            Window("O1", "W12", 2400, 2000),    // кухня-гостиная
            Window("O2", "W2", 425, 1550),      // детская
            Window("O3", "W3", 875, 1800)       // спальня родителей
        ];

        Room[] rooms =
        [
            new("R1", "kitchenLiving", "Кухня-гостиная", 26 * SquareMeter, new Point(2000, 3250)),
            new("R2", "children", "Детская", 10 * SquareMeter, new Point(5275, 2175)),
            new("R3", "bedroom", "Спальня родителей", 15 * SquareMeter, new Point(8275, 2175)),
            new("R4", "hallway", "Прихожая", 7 * SquareMeter, new Point(5850, 5500)),
            new("R5", "bathroom", "Санузел", 5 * SquareMeter, new Point(8850, 5500))
        ];

        // Данные постоянны. Обращение к Value остановит программу, если при правке в них появится ошибка
        var floor = new Floor(1, elevationMm: 0, HeightMm);
        foreach (var wall in walls)
            _ = floor.AddWall(wall).Value;
        foreach (var opening in openings)
            _ = floor.AddOpening(opening).Value;
        foreach (var room in rooms)
            _ = floor.AddRoom(room).Value;

        return new Plan(PlanMode.Apartment, [floor]);
    }

    private static Wall External(string id, Node from, Node to) =>
        Wall.Create(id, from, to, Wall.DefaultExternalThicknessMm, HeightMm, isExternal: true).Value;

    private static Wall Partition(string id, Node from, Node to) =>
        Wall.Create(id, from, to, Wall.DefaultPartitionThicknessMm, HeightMm).Value;

    private static Opening Door(string id, string wallId, int offsetMm, int widthMm) =>
        new(id, wallId, OpeningType.Door, offsetMm, widthMm, DoorHeightMm, SillMm: 0);

    private static Opening Window(string id, string wallId, int offsetMm, int widthMm) =>
        new(id, wallId, OpeningType.Window, offsetMm, widthMm, WindowHeightMm, WindowSillMm);
}
