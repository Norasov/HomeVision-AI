using AutoMapper;
using HomeVision.Application.DTOs;
using HomeVision.Application.Interfaces;
using HomeVision.Application.Responses;
using HomeVision.Domain.Entities;
using HomeVision.Domain.Planning;

namespace HomeVision.Application.Services;

public interface IListingCatalogService
{
    Task<GenericResponse<List<ListingListItemDto>>> GetPageAsync(ListingQuery query, CancellationToken cancellationToken);

    /// <summary>Скрытую публикацию видят только её автор и модератор — Manager или Admin.</summary>
    Task<GenericResponse<ListingDto>> GetAsync(Guid id, string? userId, bool isModerator, CancellationToken cancellationToken);

    Task<GenericResponse<List<string>>> GetTagsAsync(CancellationToken cancellationToken);

    Task<GenericResponse<FitCheckResultDto>> CheckFitAsync(
        Guid id, string? userId, bool isModerator, FitCheckDto dto, CancellationToken cancellationToken);
}

/// <summary>Чтение маркетплейса: сначала кэш, при промахе база.</summary>
public class ListingCatalogService(
    IListingRepository listings, IListingCache cache, IMapper mapper, GenerationSettings settings) : IListingCatalogService
{
    public async Task<GenericResponse<List<ListingListItemDto>>> GetPageAsync(ListingQuery query, CancellationToken cancellationToken) =>
        await cache.GetPageAsync(query, () => listings.GetPageAsync(query, cancellationToken), cancellationToken);

    public async Task<GenericResponse<ListingDto>> GetAsync(
        Guid id, string? userId, bool isModerator, CancellationToken cancellationToken)
    {
        var listing = await cache.GetListingAsync(id, LoadAsync, cancellationToken);

        // Права проверяются после кэша: он один на всех (К-04)
        return listing is not null && (listing.Status == ListingStatus.Published || isModerator || listing.AuthorId == userId)
            ? GenericResponse<ListingDto>.Ok(listing)
            : GenericResponse<ListingDto>.Fail(404, "Публикация не найдена.");

        async Task<ListingDto?> LoadAsync() =>
            mapper.Map<ListingDto?>(await listings.FindWithAuthorAsync(id, cancellationToken));
    }

    public async Task<GenericResponse<List<string>>> GetTagsAsync(CancellationToken cancellationToken) =>
        GenericResponse<List<string>>.Ok(await cache.GetTagsAsync(() => listings.GetTagNamesAsync(cancellationToken), cancellationToken));

    /// <summary>Сравнивает дом и отступы с участком. Гараж, бассейн и террасу не учитывает.</summary>
    public async Task<GenericResponse<FitCheckResultDto>> CheckFitAsync(
        Guid id, string? userId, bool isModerator, FitCheckDto dto, CancellationToken cancellationToken)
    {
        var response = await GetAsync(id, userId, isModerator, cancellationToken);
        if (response.Data is not { } listing)
            return GenericResponse<FitCheckResultDto>.Fail(response.Code, [.. response.Errors]);
        if (listing.Mode != PlanMode.House)
            return GenericResponse<FitCheckResultDto>.Fail(400, "На участок можно поставить только дом, а это квартира.");

        var fitsAsIs = Fits(listing.WidthMm, listing.LengthMm);
        var fitsRotated = Fits(listing.LengthMm, listing.WidthMm);
        return GenericResponse<FitCheckResultDto>.Ok(new FitCheckResultDto
        {
            Fits = fitsAsIs || fitsRotated,
            IsRotated = !fitsAsIs && fitsRotated,
            MarginMm = settings.HouseMarginMm
        });

        bool Fits(int widthMm, int lengthMm) =>
            widthMm + 2 * settings.HouseMarginMm <= dto.WidthMm && lengthMm + 2 * settings.HouseMarginMm <= dto.LengthMm;
    }
}
