using System.ComponentModel.DataAnnotations;
using HomeVision.Domain.Planning;

namespace HomeVision.Application.DTOs;

/// <summary>Анкета. Остальные поля появятся вместе с генератором на этапе 4.</summary>
public class BriefDto
{
    // Nullable, чтобы отличить пропущенное поле от первого значения перечисления
    [Required(ErrorMessage = "Поле mode обязательно: apartment или house.")]
    public PlanMode? Mode { get; init; }
}
