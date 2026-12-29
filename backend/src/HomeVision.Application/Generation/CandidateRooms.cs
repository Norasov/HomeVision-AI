using HomeVision.Domain.Planning;

namespace HomeVision.Application.Generation;

/// <summary>Превращает анкету в комнаты одного кандидата. Общая часть квартиры и дома.</summary>
internal static class CandidateRooms
{
    public static List<RoomNode> Create(Brief brief, SplitMix64 random)
    {
        var nodes = new List<RoomNode>();
        var number = 0;
        foreach (var type in brief.Rooms.GroupBy(r => r.Type))
        {
            var ofType = new List<RoomNode>();
            foreach (var request in type.SelectMany(r => Enumerable.Repeat(r, r.Count)))
            {
                number++;

                // Желательные комнаты есть только у части кандидатов, прихожая нужна любому шаблону
                if (!request.Required && request.Type != RoomCodes.Hallway && random.Next(2) == 0)
                    continue;

                var room = new Room($"R{number}", request.Type, request.Name, request.DesiredAreaMm2, Anchor: default);
                ofType.Add(new RoomNode(
                    room, request.MinAreaMm2, request.MinWidthMm, Weight: request.DesiredAreaMm2 * random.Next(1, 201),
                    request.Floor));
            }

            // Номер нужен, только если в план попало несколько комнат этого типа
            nodes.AddRange(ofType.Count > 1
                ? ofType.Select((n, i) => n with { Room = n.Room with { Name = $"{n.Room.Name} {i + 1}" } })
                : ofType);
        }

        return nodes;
    }

    public static void Shuffle<T>(List<T> items, SplitMix64 random)
    {
        for (var i = items.Count - 1; i > 0; i--)
        {
            var j = random.Next(i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }
}
