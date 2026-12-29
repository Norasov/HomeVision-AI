using HomeVision.Domain.Planning;

namespace HomeVision.Application.DTOs;

/// <summary>Результат генератора: варианты, противоречия или ни того, ни другого, если ничего не найдено.</summary>
public class GenerationRunDto
{
    public Guid Id { get; init; }

    /// <summary>Success, Conflict или NotFound.</summary>
    public string Status { get; init; } = "";

    public string Seed { get; init; } = "";

    /// <summary>Поиск остановлен по времени, повторить такой запуск точно нельзя (ПВ-02).</summary>
    public bool IsInterrupted { get; init; }

    public ConfirmedBriefDto Brief { get; init; } = new();
    public IReadOnlyList<VariantDto> Variants { get; init; } = [];
    public IReadOnlyList<ConflictDto> Conflicts { get; init; } = [];
}

public class VariantDto
{
    /// <summary>Номер от 1, с ним вариант сохраняют в проект.</summary>
    public int Number { get; init; }

    public PlanScoreDto Score { get; init; } = new();
    public PlanDto Plan { get; init; } = new();
}

/// <summary>Удобство плана от 0 до 100 и баллы за каждую часть. Правила — раздел 7.5 ТЗ.</summary>
public class PlanScoreDto
{
    public int Total { get; init; }

    /// <summary>До 25: спальни и санузел выходят в прихожую или холл.</summary>
    public int Doors { get; init; }

    /// <summary>До 5: площадь окон относительно пола.</summary>
    public int Light { get; init; }

    /// <summary>До 10: спальни смотрят на восток, гостиная и терраса — на юг.</summary>
    public int Sun { get; init; }

    /// <summary>До 15: нет слишком длинных комнат.</summary>
    public int Proportions { get; init; }

    /// <summary>До 15: санузлы стоят рядом с кухней и друг над другом.</summary>
    public int Pipes { get; init; }

    /// <summary>До 20: площади близки к желаемым.</summary>
    public int Areas { get; init; }

    /// <summary>До 10: мало места уходит на прихожую и коридоры.</summary>
    public int Corridors { get; init; }
}

/// <summary>Анкета, по которой работал генератор, вместе с подставленными значениями.</summary>
public class ConfirmedBriefDto
{
    public PlanMode Mode { get; init; }
    public int WidthMm { get; init; }
    public int LengthMm { get; init; }

    /// <summary>Стороны вычислены по площади, это условные размеры.</summary>
    public bool IsAssumed { get; init; }

    public Side EntranceSide { get; init; }
    public IReadOnlyList<Side> WindowSides { get; init; } = [];
    public IReadOnlyList<ConfirmedRoomDto> Rooms { get; init; } = [];

    /// <summary>Дом и участок, у квартиры null.</summary>
    public ConfirmedHouseDto? House { get; init; }
}

public class ConfirmedHouseDto
{
    public int Floors { get; init; }
    public int? Residents { get; init; }
    public int SiteWidthMm { get; init; }
    public int SiteLengthMm { get; init; }

    /// <summary>Стороны участка вычислены по площади.</summary>
    public bool IsSiteAssumed { get; init; }

    /// <summary>Отступ дома от границы участка.</summary>
    public int MarginMm { get; init; }

    public IReadOnlyList<ConfirmedSiteObjectDto> Objects { get; init; } = [];
}

public class ConfirmedSiteObjectDto
{
    public SiteObjectType Type { get; init; }
    public int WidthMm { get; init; }
    public int LengthMm { get; init; }
    public int MarginMm { get; init; }
    public bool Required { get; init; }
}

public class ConfirmedRoomDto
{
    public string Type { get; init; } = "";
    public string Name { get; init; } = "";
    public int Count { get; init; }
    public long DesiredAreaMm2 { get; init; }
    public bool IsAreaAssumed { get; init; }
    public bool Required { get; init; }

    /// <summary>Этаж дома, null — любой.</summary>
    public int? Floor { get; init; }
}

public class ConflictDto
{
    public string Code { get; init; } = "";
    public string Message { get; init; } = "";
    public int? RequiredMm { get; init; }
    public int? AvailableMm { get; init; }
    public long? RequiredMm2 { get; init; }
    public long? AvailableMm2 { get; init; }

    /// <summary>Поля анкеты, изменение которых может убрать противоречие.</summary>
    public IReadOnlyList<string> CanChange { get; init; } = [];
}
