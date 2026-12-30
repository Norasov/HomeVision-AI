using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Entities;

/// <summary>Сохранённый вариант плана. После создания не меняется.</summary>
public class ProjectVersion
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public Project Project { get; set; } = null!;
    public Guid? RunId { get; set; }
    public GenerationRun? Run { get; set; }
    public int Number { get; set; }

    /// <summary>Анкета, по которой создан план. У скопированного из маркетплейса проекта её нет.</summary>
    public Brief? Brief { get; set; }

    public Plan Plan { get; set; } = null!;

    /// <summary>Оформление дома снаружи. Пустое — прежний вид.</summary>
    public Appearance? Appearance { get; set; }

    /// <summary>План пришёл из чужой публикации. Такую версию и её перекрашенные копии публиковать нельзя.</summary>
    public bool IsDerivedFromListing { get; set; }

    public int SchemaVersion { get; set; }
    public DateTime CreatedAt { get; set; }
}
