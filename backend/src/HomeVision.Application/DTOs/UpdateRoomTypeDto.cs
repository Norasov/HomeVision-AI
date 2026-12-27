using System.ComponentModel.DataAnnotations;

namespace HomeVision.Application.DTOs;

public class UpdateRoomTypeDto
{
    // Границы вещественные: с целыми Range падает на числах больше int
    [Required(ErrorMessage = "Поле minAreaMm2 обязательно.")]
    [Range(0d, 1_000_000_000d, ErrorMessage = "Поле minAreaMm2: от 0 до 1000000000.")]
    public long? MinAreaMm2 { get; init; }

    [Required(ErrorMessage = "Поле minWidthMm обязательно.")]
    [Range(1, 100_000, ErrorMessage = "Поле minWidthMm: от 1 до 100000.")]
    public int? MinWidthMm { get; init; }

    [Required(ErrorMessage = "Поле defaultAreaMm2 обязательно.")]
    [Range(1d, 1_000_000_000d, ErrorMessage = "Поле defaultAreaMm2: от 1 до 1000000000.")]
    public long? DefaultAreaMm2 { get; init; }
}
