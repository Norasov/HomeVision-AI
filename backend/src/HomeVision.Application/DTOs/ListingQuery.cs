using System.ComponentModel.DataAnnotations;
using HomeVision.Domain.Planning;

namespace HomeVision.Application.DTOs;

/// <summary>Страница маркетплейса и её фильтры. Незаданный фильтр не применяется (API-15).</summary>
public class ListingQuery : PageQuery
{
    /// <summary>Часть названия, регистр не важен.</summary>
    [MaxLength(200, ErrorMessage = "Поле title: не больше 200 символов.")]
    public string? Title { get; init; }

    public PlanMode? Mode { get; init; }
    public decimal? MinAreaM2 { get; init; }
    public decimal? MaxAreaM2 { get; init; }
    public int? MaxWidthMm { get; init; }
    public int? MaxLengthMm { get; init; }
    public int? Floors { get; init; }
    public int? MinBedrooms { get; init; }
    public bool? HasGarage { get; init; }
    public bool? HasPool { get; init; }
    public bool? IsFree { get; init; }

    [MaxLength(30, ErrorMessage = "Поле tag: не больше 30 символов.")]
    public string? Tag { get; init; }
}
