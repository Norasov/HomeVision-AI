namespace HomeVision.Domain.Planning;

/// <summary>Коды типов комнат, от которых зависят проверки и шаблоны. Сами типы лежат в таблице room_types.</summary>
public static class RoomCodes
{
    public const string Living = "living";
    public const string KitchenLiving = "kitchenLiving";
    public const string KitchenDining = "kitchenDining";
    public const string Kitchen = "kitchen";
    public const string Bedroom = "bedroom";
    public const string Children = "children";
    public const string Bathroom = "bathroom";
    public const string Hallway = "hallway";
    public const string Storage = "storage";
    public const string Wardrobe = "wardrobe";

    /// <summary>Общие комнаты: через них можно проходить в другие.</summary>
    public static readonly IReadOnlyList<string> Common = [KitchenLiving, Living, KitchenDining, Kitchen];
}
