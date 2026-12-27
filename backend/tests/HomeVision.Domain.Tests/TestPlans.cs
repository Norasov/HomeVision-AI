using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Tests;

/// <summary>Короткая запись планов для тестов. Id узла строится из координат.</summary>
internal static class TestPlans
{
    public static Wall CreateWall(string id, int x1, int y1, int x2, int y2, int thicknessMm = 150) =>
        Wall.Create(id, new Node($"{x1};{y1}", x1, y1), new Node($"{x2};{y2}", x2, y2), thicknessMm, heightMm: 2800).Value;

    public static Opening CreateDoor(string id, string wallId, int offsetMm, int widthMm = 800) =>
        new(id, wallId, OpeningType.Door, offsetMm, widthMm, HeightMm: 2100, SillMm: 0);

    public static Room CreateRoom(string id, string name, int x, int y) =>
        new(id, "bedroom", name, DesiredAreaMm2: 10_000_000, new Point(x, y));

    public static Floor CreateFloor(params Wall[] walls)
    {
        var floor = new Floor(1, elevationMm: 0, heightMm: 2800);
        foreach (var wall in walls)
            Assert.Null(floor.AddWall(wall).Violation);
        return floor;
    }

    /// <summary>Четыре наружные стены 300 мм вокруг внутреннего прямоугольника с углом (0; 0).</summary>
    public static Floor CreateRectangle(int innerWidthMm, int innerHeightMm)
    {
        var right = innerWidthMm + 150;
        var bottom = innerHeightMm + 150;
        return CreateFloor(
            CreateWall("W1", -150, -150, right, -150, 300),
            CreateWall("W2", right, -150, right, bottom, 300),
            CreateWall("W3", right, bottom, -150, bottom, 300),
            CreateWall("W4", -150, bottom, -150, -150, 300));
    }
}
