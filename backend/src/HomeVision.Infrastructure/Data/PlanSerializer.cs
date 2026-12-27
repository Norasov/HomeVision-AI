using System.Text.Json;
using System.Text.Json.Serialization;
using HomeVision.Domain.Planning;

namespace HomeVision.Infrastructure.Data;

/// <summary>
/// Переводит план в JSON для столбцов jsonb и обратно. При чтении этаж собирается теми же методами,
/// что и новый, поэтому испорченный план не загрузится. Площади не хранятся: их вычисляют по стенам.
/// </summary>
public static class PlanSerializer
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public static string Serialize(Plan plan) => JsonSerializer.Serialize(
        new PlanJson(
            plan.Mode,
            plan.HouseOffset,
            [.. plan.Floors.Select(f => new FloorJson(
                f.Number, f.ElevationMm, f.HeightMm, [.. f.Walls.Select(ToJson)], f.Openings, f.Rooms))]),
        Options);

    public static Plan Deserialize(string json)
    {
        var plan = JsonSerializer.Deserialize<PlanJson>(json, Options)!;
        return new Plan(plan.Mode, [.. plan.Floors.Select(ToFloor)], plan.HouseOffset);
    }

    private static WallJson ToJson(Wall wall) =>
        new(wall.Id, wall.From, wall.To, wall.ThicknessMm, wall.HeightMm, wall.IsExternal);

    private static Floor ToFloor(FloorJson json)
    {
        var floor = new Floor(json.Number, json.ElevationMm, json.HeightMm);
        foreach (var w in json.Walls)
            _ = floor.AddWall(Wall.Create(w.Id, w.From, w.To, w.ThicknessMm, w.HeightMm, w.IsExternal).Value).Value;
        foreach (var opening in json.Openings)
            _ = floor.AddOpening(opening).Value;
        foreach (var room in json.Rooms)
            _ = floor.AddRoom(room).Value;
        return floor;
    }

    private sealed record PlanJson(PlanMode Mode, Point? HouseOffset, IReadOnlyList<FloorJson> Floors);

    private sealed record FloorJson(
        int Number, int ElevationMm, int HeightMm,
        IReadOnlyList<WallJson> Walls, IReadOnlyList<Opening> Openings, IReadOnlyList<Room> Rooms);

    private sealed record WallJson(string Id, Node From, Node To, int ThicknessMm, int HeightMm, bool IsExternal);
}
