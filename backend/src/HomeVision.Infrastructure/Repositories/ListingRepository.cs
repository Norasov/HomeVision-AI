using HomeVision.Application.DTOs;
using HomeVision.Application.Interfaces;
using HomeVision.Application.Responses;
using HomeVision.Domain.Entities;
using HomeVision.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace HomeVision.Infrastructure.Repositories;

public class ListingRepository(AppDbContext context) : IListingRepository
{
    public void Add(Listing listing) => context.Listings.Add(listing);

    public Task<Listing?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        context.Listings
            .Include(l => l.Tags)
            .FirstOrDefaultAsync(l => l.Id == id && l.Status != ListingStatus.Removed, cancellationToken);

    public Task<ListingWithAuthor?> FindWithAuthorAsync(Guid id, CancellationToken cancellationToken)
    {
        // Left join: профиля автора может не быть
        var query =
            from listing in context.Listings.AsNoTracking().Include(l => l.Tags)
            where listing.Id == id && listing.Status != ListingStatus.Removed
            join profile in context.AuthorProfiles.AsNoTracking() on listing.AuthorId equals profile.UserId into profiles
            from author in profiles.DefaultIfEmpty()
            select new ListingWithAuthor(listing, author);
        return query.FirstOrDefaultAsync(cancellationToken);
    }

    public Task<PagedResponse<List<ListingListItemDto>>> GetPageAsync(ListingQuery query, CancellationToken cancellationToken)
    {
        var items =
            from listing in Filter(query)
            join profile in context.AuthorProfiles on listing.AuthorId equals profile.UserId into profiles
            from author in profiles.DefaultIfEmpty()
            select new ListingListItemDto
            {
                Id = listing.Id,
                Title = listing.Title,
                AuthorName = author == null ? null : author.DisplayName,
                Price = listing.Price,
                Currency = listing.Currency,
                Mode = listing.Mode,
                TotalAreaM2 = listing.TotalAreaM2,
                WidthMm = listing.WidthMm,
                LengthMm = listing.LengthMm,
                Floors = listing.Floors,
                Bedrooms = listing.Bedrooms,
                HasGarage = listing.HasGarage,
                HasPool = listing.HasPool,
                CreatedAt = listing.CreatedAt,
                Tags = listing.Tags.Select(t => t.Name).OrderBy(n => n).ToList(),
                StyleId = QueryExtensions.GetStyleId(listing.Appearance),
                VariantId = QueryExtensions.GetVariantId(listing.Appearance)
            };
        return items
            .OrderByDescending(l => l.CreatedAt)
            .ThenBy(l => l.Id)
            .ToPagedResponseAsync(query, cancellationToken);
    }

    public Task<List<string>> GetTagNamesAsync(CancellationToken cancellationToken) =>
        context.Tags
            .Where(t => t.Listings.Any(l => l.Status == ListingStatus.Published))
            .Select(t => t.Name)
            .OrderBy(n => n)
            .ToListAsync(cancellationToken);

    public Task<List<Tag>> FindTagsAsync(List<string> names, CancellationToken cancellationToken) =>
        context.Tags.Where(t => names.Contains(t.Name)).ToListAsync(cancellationToken);

    public Task<bool> TrySaveAsync(CancellationToken cancellationToken) => context.TrySaveAsync(cancellationToken);

    private IQueryable<Listing> Filter(ListingQuery query)
    {
        var listings = context.Listings.Where(l => l.Status == ListingStatus.Published);
        if (query.Title is not null)
            listings = listings.Where(l => l.Title.ToLower().Contains(query.Title.ToLower()));
        if (query.Mode is not null)
            listings = listings.Where(l => l.Mode == query.Mode);
        if (query.MinAreaM2 is not null)
            listings = listings.Where(l => l.TotalAreaM2 >= query.MinAreaM2);
        if (query.MaxAreaM2 is not null)
            listings = listings.Where(l => l.TotalAreaM2 <= query.MaxAreaM2);
        if (query.MaxWidthMm is not null)
            listings = listings.Where(l => l.WidthMm <= query.MaxWidthMm);
        if (query.MaxLengthMm is not null)
            listings = listings.Where(l => l.LengthMm <= query.MaxLengthMm);
        if (query.Floors is not null)
            listings = listings.Where(l => l.Floors == query.Floors);
        if (query.MinBedrooms is not null)
            listings = listings.Where(l => l.Bedrooms >= query.MinBedrooms);
        if (query.HasGarage is not null)
            listings = listings.Where(l => l.HasGarage == query.HasGarage);
        if (query.HasPool is not null)
            listings = listings.Where(l => l.HasPool == query.HasPool);
        if (query.IsFree is not null)
            listings = listings.Where(l => l.Price == 0 == query.IsFree);
        if (query.Tag is not null)
        {
            var tag = query.Tag.Trim().ToLowerInvariant();    // так метки записаны в базе
            listings = listings.Where(l => l.Tags.Any(t => t.Name == tag));
        }

        return listings;
    }
}
