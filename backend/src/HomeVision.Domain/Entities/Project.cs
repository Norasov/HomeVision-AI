using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Entities;

/// <summary>Проект. У черновика гостя нет владельца, вместо него хранится хеш секретного ключа.</summary>
public class Project
{
    public Guid Id { get; set; }
    public string? OwnerId { get; set; }
    public string? DraftKeyHash { get; set; }
    public string Title { get; set; } = "";
    public PlanMode Mode { get; set; }
    public int CurrentVersionNumber { get; set; }

    /// <summary>Растёт при каждом изменении и защищает от перезаписи чужих правок (Б-18).</summary>
    public int Revision { get; set; }

    public Guid? SourceListingId { get; set; }
    public Listing? SourceListing { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public List<ProjectVersion> Versions { get; set; } = [];
}
