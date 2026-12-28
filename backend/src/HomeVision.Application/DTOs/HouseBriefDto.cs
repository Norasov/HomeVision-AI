using System.ComponentModel.DataAnnotations;
using HomeVision.Domain.Planning;

namespace HomeVision.Application.DTOs;

/// <summary>Участок: либо площадь, либо обе стороны. Ширина идёт с запада на восток, длина — с севера на юг.</summary>
public record SiteDto
{
    [Range(1, 200_000, ErrorMessage = "Поле site.widthMm: от 1 до 200000.")]
    public int? WidthMm { get; init; }

    [Range(1, 200_000, ErrorMessage = "Поле site.lengthMm: от 1 до 200000.")]
    public int? LengthMm { get; init; }

    public decimal? AreaM2 { get; init; }

    /// <summary>Сторона улицы: отсюда въезд, сюда же выходит входная дверь. По умолчанию юг.</summary>
    public Side? EntranceSide { get; init; }
}

/// <summary>Дом по наружным граням стен: общая площадь всех этажей либо обе стороны. Можно не указывать ничего.</summary>
public record HouseDto
{
    [Range(1, 2, ErrorMessage = "Поле house.floors: 1 или 2.")]
    public int Floors { get; init; } = 1;

    public decimal? TotalAreaM2 { get; init; }

    [Range(1, 200_000, ErrorMessage = "Поле house.widthMm: от 1 до 200000.")]
    public int? WidthMm { get; init; }

    [Range(1, 200_000, ErrorMessage = "Поле house.lengthMm: от 1 до 200000.")]
    public int? LengthMm { get; init; }
}

public class OutdoorDto
{
    public SpacesDto? GarageSpaces { get; init; }

    public SpacesDto? CanopySpaces { get; init; }

    public SizedObjectDto? Terrace { get; init; }

    public SizedObjectDto? Pool { get; init; }

    /// <summary>Саду достаётся всё свободное место, поэтому это пожелание выполняется всегда.</summary>
    public GardenDto? Garden { get; init; }
}

public class SpacesDto
{
    [Range(0, 2, ErrorMessage = "Поля garageSpaces.value и canopySpaces.value: от 0 до 2.")]
    public int Value { get; init; }

    public bool Required { get; init; } = true;
}

/// <summary>Терраса или бассейн. Без размеров берутся значения по умолчанию.</summary>
public class SizedObjectDto
{
    [Range(1_000, 50_000, ErrorMessage = "Ширина террасы и бассейна widthMm: от 1000 до 50000.")]
    public int? WidthMm { get; init; }

    [Range(1_000, 50_000, ErrorMessage = "Длина террасы и бассейна lengthMm: от 1000 до 50000.")]
    public int? LengthMm { get; init; }

    public bool Required { get; init; } = true;
}

public class GardenDto
{
    public bool Required { get; init; } = true;
}
