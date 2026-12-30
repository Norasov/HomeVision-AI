using System.ComponentModel.DataAnnotations;
using HomeVision.Domain.Entities;
using HomeVision.Domain.Planning;

namespace HomeVision.Application.DTOs;

/// <summary>Тексты публикации. Цену и статус этот запрос не меняет (API-08).</summary>
public class UpdateListingDto
{
    [Required(ErrorMessage = "Поле title обязательно.")]
    [MaxLength(200, ErrorMessage = "Поле title: не больше 200 символов.")]
    public string? Title { get; init; }

    [MaxLength(4000, ErrorMessage = "Поле description: не больше 4000 символов.")]
    public string? Description { get; init; }

    /// <summary>Условия использования проекта.</summary>
    [MaxLength(2000, ErrorMessage = "Поле terms: не больше 2000 символов.")]
    public string? Terms { get; init; }

    /// <summary>Метки. Регистр не важен, новые создаются сами.</summary>
    [MaxLength(10, ErrorMessage = "Поле tags: не больше 10 меток.")]
    public List<string?>? Tags { get; init; }
}

public class CreateListingDto : UpdateListingDto
{
    [Required(ErrorMessage = "Поле projectId обязательно.")]
    public Guid? ProjectId { get; init; }

    [Required(ErrorMessage = "Поле versionNumber обязательно.")]
    public int? VersionNumber { get; init; }
}

public class SetPriceDto
{
    /// <summary>0 — снова бесплатно.</summary>
    [Required(ErrorMessage = "Поле price обязательно.")]
    [Range(0, 1_000_000_000, ErrorMessage = "Поле price: от 0 до 1000000000.")]
    public decimal? Price { get; init; }

    [Required(ErrorMessage = "Поле currency обязательно.")]
    [RegularExpression("^[A-Z]{3}$", ErrorMessage = "Поле currency: код валюты из трёх заглавных букв, например USD.")]
    public string? Currency { get; init; }
}

public class SetVisibilityDto
{
    [Required(ErrorMessage = "Поле isVisible обязательно.")]
    public bool? IsVisible { get; init; }
}

/// <summary>Размеры участка в мм, на который хотят поставить дом.</summary>
public class FitCheckDto
{
    [Required(ErrorMessage = "Поле widthMm обязательно.")]
    [Range(1, 200_000, ErrorMessage = "Поле widthMm: от 1 до 200000.")]
    public int? WidthMm { get; init; }

    [Required(ErrorMessage = "Поле lengthMm обязательно.")]
    [Range(1, 200_000, ErrorMessage = "Поле lengthMm: от 1 до 200000.")]
    public int? LengthMm { get; init; }
}

public class FitCheckResultDto
{
    public bool Fits { get; init; }

    /// <summary>Дом помещается, только если повернуть его на 90°.</summary>
    public bool IsRotated { get; init; }

    /// <summary>Учтённый отступ дома от каждой границы.</summary>
    public int MarginMm { get; init; }
}

/// <summary>Публикация в списке, без плана (API-06).</summary>
public class ListingListItemDto
{
    public Guid Id { get; init; }
    public string Title { get; init; } = "";

    /// <summary>Имя из профиля автора. Пустое, если автор его не заполнил.</summary>
    public string? AuthorName { get; init; }

    public decimal Price { get; init; }
    public string Currency { get; init; } = "";
    public PlanMode Mode { get; init; }
    public decimal TotalAreaM2 { get; init; }
    public int WidthMm { get; init; }
    public int LengthMm { get; init; }
    public int Floors { get; init; }
    public int Bedrooms { get; init; }
    public bool HasGarage { get; init; }
    public bool HasPool { get; init; }
    public DateTime CreatedAt { get; init; }
    public List<string> Tags { get; init; } = [];

    /// <summary>Стиль и вариант дома. Пустые — прежний вид.</summary>
    public string? StyleId { get; init; }
    public string? VariantId { get; init; }
}

/// <summary>Публикация целиком. Лежит в общем кэше, поэтому полей для конкретного пользователя здесь нет (К-04).</summary>
public class ListingDto : ListingListItemDto
{
    public string AuthorId { get; init; } = "";
    public ListingStatus Status { get; init; }
    public string Description { get; init; } = "";
    public string Terms { get; init; } = "";
    public PlanDto Plan { get; init; } = new();
    public AppearanceDto? Appearance { get; init; }
}
