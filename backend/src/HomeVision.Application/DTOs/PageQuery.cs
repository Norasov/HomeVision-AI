using System.ComponentModel.DataAnnotations;

namespace HomeVision.Application.DTOs;

/// <summary>Номер и размер страницы (API-17).</summary>
public class PageQuery
{
    [Range(1, 1_000_000, ErrorMessage = "Поле pageNumber: от 1 до 1000000.")]
    public int PageNumber { get; init; } = 1;

    [Range(1, 50, ErrorMessage = "Поле pageSize: от 1 до 50.")]
    public int PageSize { get; init; } = 10;
}
