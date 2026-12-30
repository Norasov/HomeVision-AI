using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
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

    /// <summary>Оформление дома. Без него — прежний вид.</summary>
    public AppearanceDto? Appearance { get; init; }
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

    /// <summary>Оформление дома. Без него — прежний вид.</summary>
    public AppearanceDto? Appearance { get; init; }
}

/// <summary>Новая версия с тем же планом и другим оформлением. Генератор не запускается.</summary>
public class AddAppearanceVersionDto
{
    /// <summary>Версия этого же проекта, из которой берётся план.</summary>
    [Required(ErrorMessage = "Поле sourceVersionNumber обязательно.")]
    public int? SourceVersionNumber { get; init; }

    /// <summary>Ревизия, которую клиент видел последней (Б-18).</summary>
    [Required(ErrorMessage = "Поле revision обязательно.")]
    public int? Revision { get; init; }

    /// <summary>null возвращает прежний вид. Пропустить поле нельзя: иначе ошибка клиента молча сбросила бы фасад.</summary>
    [JsonRequired]
    public AppearanceDto? Appearance { get; init; }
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
    public AppearanceDto? Appearance { get; set; }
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

    /// <summary>Стиль и вариант текущей версии. Пустые — прежний вид.</summary>
    public string? StyleId { get; init; }
    public string? VariantId { get; init; }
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
    public AppearanceDto? Appearance { get; init; }
}

public class ProjectVersionListItemDto
{
    public int Number { get; init; }
    public DateTime CreatedAt { get; init; }
    public string? StyleId { get; init; }
    public string? VariantId { get; init; }
}
