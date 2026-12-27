using System.ComponentModel.DataAnnotations;
using HomeVision.Domain.Planning;

namespace HomeVision.Application.DTOs;

/// <summary>Страница списка «Мои проекты» и его фильтры.</summary>
public class ProjectQuery : PageQuery
{
    /// <summary>Часть названия, регистр не важен.</summary>
    [MaxLength(200, ErrorMessage = "Поле title: не больше 200 символов.")]
    public string? Title { get; init; }

    public PlanMode? Mode { get; init; }
}
