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

    /// <summary>Гостевой туалет: унитаз и раковина.</summary>
    public const string Toilet = "toilet";

    /// <summary>Котельная бывает только в доме на первом этаже.</summary>
    public const string Boiler = "boiler";
    public const string Hallway = "hallway";
    public const string Storage = "storage";
    public const string Wardrobe = "wardrobe";
    public const string Hall = "hall";
    public const string Corridor = "corridor";

    /// <summary>Лестничная клетка. Её добавляет сервер, в справочнике такого типа нет.</summary>
    public const string Stairs = "stairs";

    public static readonly IReadOnlyList<string> Kitchens = [KitchenLiving, KitchenDining, Kitchen];

    /// <summary>Общие комнаты: через них можно проходить в другие.</summary>
    public static readonly IReadOnlyList<string> Common = [KitchenLiving, Living, KitchenDining, Kitchen];
}
