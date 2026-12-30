using HomeVision.Domain.Planning;

namespace HomeVision.Domain.Entities;

public enum ListingStatus
{
    Published,
    Hidden,
    Removed
}

/// <summary>
/// Публикация в маркетплейсе. Хранит свою копию плана, поэтому не зависит от проекта автора.
/// Размеры и число комнат вынесены из плана в столбцы для поиска.
/// </summary>
public class Listing
{
    public Guid Id { get; set; }
    public string AuthorId { get; set; } = "";
    public Guid? ProjectVersionId { get; set; }
    public ProjectVersion? ProjectVersion { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Terms { get; set; } = "";
    public decimal Price { get; set; }
    public string Currency { get; set; } = "";
    public ListingStatus Status { get; set; }
    public Plan Plan { get; set; } = null!;
    public Appearance? Appearance { get; set; }
    public PlanMode Mode { get; set; }
    public decimal TotalAreaM2 { get; set; }
    public int WidthMm { get; set; }
    public int LengthMm { get; set; }
    public int Floors { get; set; }
    public int Bedrooms { get; set; }
    public bool HasGarage { get; set; }
    public bool HasPool { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<Tag> Tags { get; set; } = [];
    public List<AccessRequest> AccessRequests { get; set; } = [];

    /// <summary>Скрытую публикацию по-прежнему видит её автор.</summary>
    public bool IsVisibleTo(string? userId) => Status == ListingStatus.Published || AuthorId == userId;
}
