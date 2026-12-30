using HomeVision.Application.DTOs;
using HomeVision.Application.Interfaces;
using HomeVision.Application.Responses;
using HomeVision.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace HomeVision.Application.Services;

public interface IAccessRequestService
{
    /// <summary>Заявка на платный проект.</summary>
    Task<GenericResponse<AccessRequestDto>> CreateAsync(
        Guid listingId, string userId, CreateAccessRequestDto dto, CancellationToken cancellationToken);

    /// <summary>Решение автора. Его можно изменить.</summary>
    Task<GenericResponse<AccessRequestDto>> DecideAsync(
        Guid listingId, string buyerId, string userId, bool isApproved, CancellationToken cancellationToken);

    Task<GenericResponse<List<AccessRequestDto>>> GetIncomingAsync(string userId, PageQuery page, CancellationToken cancellationToken);

    Task<GenericResponse<List<AccessRequestDto>>> GetOutgoingAsync(string userId, PageQuery page, CancellationToken cancellationToken);

    /// <summary>Копирует план в новый проект пользователя. Для платной публикации нужна одобренная заявка.</summary>
    Task<GenericResponse<CreatedProjectDto>> CopyAsync(Guid listingId, string userId, CancellationToken cancellationToken);
}

/// <summary>Доступ к чужим проектам: заявки и копирование. Всё читается из базы, а не из кэша (К-04).</summary>
public class AccessRequestService(
    IListingRepository listings, IAccessRequestRepository requests, IProjectRepository projects,
    ILogger<AccessRequestService> logger) : IAccessRequestService
{
    public async Task<GenericResponse<AccessRequestDto>> CreateAsync(
        Guid listingId, string userId, CreateAccessRequestDto dto, CancellationToken cancellationToken)
    {
        if (await FindVisibleAsync(listingId, userId, cancellationToken) is not { } listing)
            return Fail(404, ListingNotFound);
        if (listing.AuthorId == userId)
            return Fail(400, "Это ваша публикация, заявка не нужна.");
        if (listing.Price == 0)
            return Fail(400, "Проект бесплатный, его можно скопировать без заявки.");
        if (await requests.FindAsync(listingId, userId, cancellationToken) is not null)
            return AlreadyExists();

        requests.Add(new AccessRequest
        {
            ListingId = listingId,
            BuyerId = userId,
            Status = AccessRequestStatus.Pending,
            Message = dto.Message?.Trim() ?? "",
            CreatedAt = DateTime.UtcNow
        });
        return await requests.TrySaveAsync(cancellationToken)
            ? GenericResponse<AccessRequestDto>.Ok(await requests.GetAsync(listingId, userId, cancellationToken), code: 201)
            : AlreadyExists();    // вторую из двух одновременных заявок остановил первичный ключ
    }

    public async Task<GenericResponse<AccessRequestDto>> DecideAsync(
        Guid listingId, string buyerId, string userId, bool isApproved, CancellationToken cancellationToken)
    {
        var listing = await listings.FindAsync(listingId, cancellationToken);
        if (listing is null || listing.AuthorId != userId)
            return Fail(404, ListingNotFound);
        if (await requests.FindAsync(listingId, buyerId, cancellationToken) is not { } request)
            return Fail(404, "Заявка не найдена.");

        request.Status = isApproved ? AccessRequestStatus.Approved : AccessRequestStatus.Rejected;
        request.DecidedAt = DateTime.UtcNow;
        await requests.TrySaveAsync(cancellationToken);
        logger.LogInformation("Request of {BuyerId} for listing {ListingId}: {Status}", buyerId, listingId, request.Status);
        return GenericResponse<AccessRequestDto>.Ok(await requests.GetAsync(listingId, buyerId, cancellationToken));
    }

    public async Task<GenericResponse<List<AccessRequestDto>>> GetIncomingAsync(
        string userId, PageQuery page, CancellationToken cancellationToken) =>
        await requests.GetIncomingAsync(userId, page, cancellationToken);

    public async Task<GenericResponse<List<AccessRequestDto>>> GetOutgoingAsync(
        string userId, PageQuery page, CancellationToken cancellationToken) =>
        await requests.GetOutgoingAsync(userId, page, cancellationToken);

    public async Task<GenericResponse<CreatedProjectDto>> CopyAsync(
        Guid listingId, string userId, CancellationToken cancellationToken)
    {
        if (await FindVisibleAsync(listingId, userId, cancellationToken) is not { } listing)
            return GenericResponse<CreatedProjectDto>.Fail(404, ListingNotFound);

        if (listing.Price > 0 && listing.AuthorId != userId)
        {
            var request = await requests.FindAsync(listingId, userId, cancellationToken);
            if (request?.Status != AccessRequestStatus.Approved)
            {
                logger.LogWarning("Copy of listing {ListingId} denied", listingId);
                return GenericResponse<CreatedProjectDto>.Fail(403, "Проект платный. Сначала автор должен одобрить вашу заявку.");
            }
        }

        var now = DateTime.UtcNow;
        var project = new Project
        {
            OwnerId = userId,
            Title = listing.Title,
            Mode = listing.Mode,
            CurrentVersionNumber = 1,
            Revision = 1,
            SourceListingId = listing.Id,
            CreatedAt = now,
            UpdatedAt = now,
            Versions =
            [
                new ProjectVersion
                {
                    Number = 1,
                    Plan = listing.Plan,
                    Appearance = listing.Appearance,
                    IsDerivedFromListing = true,
                    SchemaVersion = PlanDto.CurrentSchemaVersion,
                    CreatedAt = now
                }
            ]
        };
        projects.Add(project);
        await projects.TrySaveAsync(cancellationToken);
        logger.LogInformation("Project {ProjectId} copied from listing {ListingId}", project.Id, listingId);
        return GenericResponse<CreatedProjectDto>.Ok(new CreatedProjectDto { Id = project.Id, Revision = project.Revision }, code: 201);
    }

    private async Task<Listing?> FindVisibleAsync(Guid id, string userId, CancellationToken cancellationToken) =>
        await listings.FindAsync(id, cancellationToken) is { } listing && listing.IsVisibleTo(userId) ? listing : null;

    private const string ListingNotFound = "Публикация не найдена.";

    private static GenericResponse<AccessRequestDto> AlreadyExists() => Fail(409, "Вы уже отправили заявку на этот проект.");

    private static GenericResponse<AccessRequestDto> Fail(int code, string error) => GenericResponse<AccessRequestDto>.Fail(code, error);
}
