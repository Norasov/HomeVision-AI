using HomeVision.Application.DTOs;
using HomeVision.Application.Interfaces;
using HomeVision.Application.Responses;
using HomeVision.Domain.Entities;
using HomeVision.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace HomeVision.Infrastructure.Repositories;

public class AccessRequestRepository(AppDbContext context) : IAccessRequestRepository
{
    public void Add(AccessRequest request) => context.AccessRequests.Add(request);

    public Task<AccessRequest?> FindAsync(Guid listingId, string buyerId, CancellationToken cancellationToken) =>
        context.AccessRequests.FirstOrDefaultAsync(r => r.ListingId == listingId && r.BuyerId == buyerId, cancellationToken);

    public Task<AccessRequestDto> GetAsync(Guid listingId, string buyerId, CancellationToken cancellationToken) =>
        ToDto(context.AccessRequests.Where(r => r.ListingId == listingId && r.BuyerId == buyerId)).SingleAsync(cancellationToken);

    public Task<PagedResponse<List<AccessRequestDto>>> GetIncomingAsync(
        string authorId, PageQuery page, CancellationToken cancellationToken) =>
        GetPageAsync(context.AccessRequests.Where(r => r.Listing.AuthorId == authorId), page, cancellationToken);

    public Task<PagedResponse<List<AccessRequestDto>>> GetOutgoingAsync(
        string buyerId, PageQuery page, CancellationToken cancellationToken) =>
        GetPageAsync(context.AccessRequests.Where(r => r.BuyerId == buyerId), page, cancellationToken);

    public Task<bool> TrySaveAsync(CancellationToken cancellationToken) => context.TrySaveAsync(cancellationToken);

    private Task<PagedResponse<List<AccessRequestDto>>> GetPageAsync(
        IQueryable<AccessRequest> requests, PageQuery page, CancellationToken cancellationToken) =>
        ToDto(requests)
            .OrderByDescending(r => r.CreatedAt)
            .ThenBy(r => r.ListingId)
            .ThenBy(r => r.BuyerId)
            .ToPagedResponseAsync(page, cancellationToken);

    /// <summary>Join с покупателем: в заявке хранится только его Id.</summary>
    private IQueryable<AccessRequestDto> ToDto(IQueryable<AccessRequest> requests) =>
        from request in requests
        join buyer in context.Users on request.BuyerId equals buyer.Id
        select new AccessRequestDto
        {
            ListingId = request.ListingId,
            ListingTitle = request.Listing.Title,
            BuyerId = request.BuyerId,
            BuyerName = buyer.FullName,
            Status = request.Status,
            Message = request.Message,
            CreatedAt = request.CreatedAt,
            DecidedAt = request.DecidedAt
        };
}
