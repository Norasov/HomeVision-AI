using System.ComponentModel.DataAnnotations;
using HomeVision.Domain.Entities;

namespace HomeVision.Application.DTOs;

public class CreateAccessRequestDto
{
    [MaxLength(1000, ErrorMessage = "Поле message: не больше 1000 символов.")]
    public string? Message { get; init; }
}

public class DecideAccessRequestDto
{
    [Required(ErrorMessage = "Поле isApproved обязательно.")]
    public bool? IsApproved { get; init; }
}

public class AccessRequestDto
{
    public Guid ListingId { get; init; }
    public string ListingTitle { get; init; } = "";
    public string BuyerId { get; init; } = "";
    public string BuyerName { get; init; } = "";
    public AccessRequestStatus Status { get; init; }
    public string Message { get; init; } = "";
    public DateTime CreatedAt { get; init; }
    public DateTime? DecidedAt { get; init; }
}
