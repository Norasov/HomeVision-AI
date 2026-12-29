using System.ComponentModel.DataAnnotations;
using HomeVision.Domain.Planning;

namespace HomeVision.Application.DTOs;

/// <summary>Анкета.</summary>
public record BriefDto
{
    // Nullable, чтобы отличить пропущенное поле от первого значения перечисления
    [Required(ErrorMessage = "Поле mode обязательно: apartment или house.")]
    public PlanMode? Mode { get; init; }

    public ApartmentDto? Apartment { get; init; }

    /// <summary>Участок, обязателен для дома.</summary>
    public SiteDto? Site { get; init; }

    public HouseDto? House { get; init; }

    /// <summary>Сколько человек будет жить. От четырёх сервер добавляет второй санузел, если комнаты не указаны.</summary>
    [Range(1, 15, ErrorMessage = "Поле residents: от 1 до 15.")]
    public int? Residents { get; init; }

    public OutdoorDto? Outdoor { get; init; }

    /// <summary>Если список не передан, сервер подставит набор комнат по площади и числу жильцов.</summary>
    [MaxLength(30, ErrorMessage = "Поле rooms: не больше 30 записей.")]
    public List<RoomRequestDto>? Rooms { get; init; }

    /// <summary>Целое число строкой: JavaScript теряет точность больших чисел. Без него сервер выберет случайное.</summary>
    public string? Seed { get; init; }
}

/// <summary>Размеры квартиры внутри наружных стен: либо площадь, либо обе стороны.</summary>
public record ApartmentDto
{
    public decimal? TotalAreaM2 { get; init; }

    [Range(1, int.MaxValue, ErrorMessage = "Поле apartment.widthMm должно быть больше нуля.")]
    public int? WidthMm { get; init; }

    [Range(1, int.MaxValue, ErrorMessage = "Поле apartment.lengthMm должно быть больше нуля.")]
    public int? LengthMm { get; init; }

    /// <summary>По умолчанию юг.</summary>
    public Side? EntranceSide { get; init; }

    /// <summary>Где разрешены окна. По умолчанию все стороны, кроме стороны входа.</summary>
    [MaxLength(4, ErrorMessage = "Поле apartment.windowSides: не больше 4 сторон.")]
    public List<Side>? WindowSides { get; init; }
}

public class RoomRequestDto
{
    [Required(ErrorMessage = "У комнаты не указан type.")]
    [MaxLength(50, ErrorMessage = "Поле type: не больше 50 символов.")]
    public string? Type { get; init; }

    [Range(1, 15, ErrorMessage = "Поле count: от 1 до 15.")]
    public int Count { get; init; } = 1;

    [Range(1.0, 300.0, ErrorMessage = "Поле desiredAreaM2: от 1 до 300.")]
    public decimal? DesiredAreaM2 { get; init; }

    public bool Required { get; init; } = true;

    /// <summary>Этаж дома. Если не указан, этаж выберет генератор. Для квартиры не используется.</summary>
    [Range(1, 2, ErrorMessage = "Поле floor: 1 или 2.")]
    public int? Floor { get; init; }
}
