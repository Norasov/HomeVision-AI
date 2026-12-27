using System.ComponentModel.DataAnnotations;
using HomeVision.Domain.Planning;

namespace HomeVision.Application.DTOs;

/// <summary>Анкета. Поля дома и участка появятся на этапе 6.</summary>
public class BriefDto
{
    // Nullable, чтобы отличить пропущенное поле от первого значения перечисления
    [Required(ErrorMessage = "Поле mode обязательно: apartment или house.")]
    public PlanMode? Mode { get; init; }

    public ApartmentDto? Apartment { get; init; }

    /// <summary>Если список не передан, сервер подставит набор комнат по площади.</summary>
    public List<RoomRequestDto>? Rooms { get; init; }

    /// <summary>Целое число строкой: JavaScript теряет точность больших чисел. Без него сервер выберет случайное.</summary>
    public string? Seed { get; init; }
}

/// <summary>Размеры квартиры внутри наружных стен: либо площадь, либо обе стороны.</summary>
public class ApartmentDto
{
    public decimal? TotalAreaM2 { get; init; }

    [Range(1, int.MaxValue, ErrorMessage = "Поле apartment.widthMm должно быть больше нуля.")]
    public int? WidthMm { get; init; }

    [Range(1, int.MaxValue, ErrorMessage = "Поле apartment.lengthMm должно быть больше нуля.")]
    public int? LengthMm { get; init; }

    /// <summary>По умолчанию юг.</summary>
    public Side? EntranceSide { get; init; }

    /// <summary>Где разрешены окна. По умолчанию все стороны, кроме стороны входа.</summary>
    public List<Side>? WindowSides { get; init; }
}

public class RoomRequestDto
{
    [Required(ErrorMessage = "У комнаты не указан type.")]
    public string? Type { get; init; }

    [Range(1, 15, ErrorMessage = "Поле count: от 1 до 15.")]
    public int Count { get; init; } = 1;

    [Range(1.0, 300.0, ErrorMessage = "Поле desiredAreaM2: от 1 до 300.")]
    public decimal? DesiredAreaM2 { get; init; }

    public bool Required { get; init; } = true;
}
