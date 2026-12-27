namespace HomeVision.Domain.Entities;

public enum AccessRequestStatus
{
    Pending,
    Approved,
    Rejected
}

/// <summary>Заявка покупателя на платный проект. Ключ — публикация и покупатель вместе.</summary>
public class AccessRequest
{
    public Guid ListingId { get; set; }
    public Listing Listing { get; set; } = null!;
    public string BuyerId { get; set; } = "";
    public AccessRequestStatus Status { get; set; }
    public string Message { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime? DecidedAt { get; set; }
}
