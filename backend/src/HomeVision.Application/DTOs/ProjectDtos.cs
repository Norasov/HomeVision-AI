using System.ComponentModel.DataAnnotations;
using HomeVision.Domain.Planning;

namespace HomeVision.Application.DTOs;

public class CreateProjectDto
{
    [Required(ErrorMessage = "Поле title обязательно.")]
    [MaxLength(200, ErrorMessage = "Поле title: не больше 200 символов.")]
    public string? Title { get; init; }

    [Required(ErrorMessage = "Поле runId обязательно.")]
    public Guid? RunId { get; init; }

    [Required(ErrorMessage = "Поле variantNumber обязательно.")]
    public int? VariantNumber { get; init; }
}

public class UpdateProjectDto
{
    [Required(ErrorMessage = "Поле title обязательно.")]
    [MaxLength(200, ErrorMessage = "Поле title: не больше 200 символов.")]
    public string? Title { get; init; }

    /// <summary>Ревизия, которую клиент видел последней (Б-18).</summary>
    [Required(ErrorMessage = "Поле revision обязательно.")]
    public int? Revision { get; init; }
}

public class AddProjectVersionDto
{
    [Required(ErrorMessage = "Поле runId обязательно.")]
    public Guid? RunId { get; init; }

    [Required(ErrorMessage = "Поле variantNumber обязательно.")]
    public int? VariantNumber { get; init; }

    /// <summary>Ревизия, которую клиент видел последней (Б-18).</summary>
    [Required(ErrorMessage = "Поле revision обязательно.")]
    public int? Revision { get; init; }
}

/// <summary>Проект с текущим планом.</summary>
public class ProjectDto
{
    public Guid Id { get; init; }
    public string Title { get; init; } = "";
    public PlanMode Mode { get; init; }
    public int CurrentVersionNumber { get; init; }
    public int Revision { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime UpdatedAt { get; init; }
    public PlanDto Plan { get; set; } = new();
}

public class ProjectListItemDto
{
    public Guid Id { get; init; }
    public string Title { get; init; } = "";
    public PlanMode Mode { get; init; }
    public int CurrentVersionNumber { get; init; }
    public int Revision { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime UpdatedAt { get; init; }
}

/// <summary>Ответ на создание. Ключ черновика получает только гость и только один раз (Б-15).</summary>
public class CreatedProjectDto
{
    public Guid Id { get; init; }
    public int Revision { get; init; }
    public string? DraftKey { get; init; }
}

public class ProjectVersionDto
{
    public int Number { get; init; }
    public DateTime CreatedAt { get; init; }
    public PlanDto Plan { get; init; } = new();
}

public class ProjectVersionListItemDto
{
    public int Number { get; init; }
    public DateTime CreatedAt { get; init; }
}
