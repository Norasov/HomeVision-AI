using Asp.Versioning;
using HomeVision.Application.DTOs;
using HomeVision.Application.Responses;
using HomeVision.Application.Security;
using HomeVision.Application.Services;
using HomeVision.WebApi.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HomeVision.WebApi.Controllers.V1;

/// <summary>Маркетплейс. Читать могут все, публиковать и копировать — вошедшие.</summary>
[ApiVersion("1.0")]
public class ListingsController(
    IListingCatalogService catalog, IListingService listingService, IAccessRequestService accessRequests) : ApiControllerBase
{
    /// <summary>Поиск публикаций, новые сверху. Планов в списке нет.</summary>
    [HttpGet]
    [EnableCors(WebApiRegistration.PublicReadPolicy)]
    [ProducesResponseType<PagedResponse<List<ListingListItemDto>>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<GenericResponse<List<ListingListItemDto>>>> Search(
        [FromQuery] ListingQuery query, CancellationToken cancellationToken) =>
        ToResponse(await catalog.GetPageAsync(query, cancellationToken));

    /// <summary>Публикация с планом. Скрытую видят только её автор, Manager и Admin.</summary>
    [HttpGet("{id:guid}")]
    [EnableCors(WebApiRegistration.PublicReadPolicy)]
    public async Task<ActionResult<GenericResponse<ListingDto>>> GetById(Guid id, CancellationToken cancellationToken) =>
        ToResponse(await catalog.GetAsync(id, UserId, IsModerator, cancellationToken));

    /// <summary>Публикует версию своего проекта. Публикация бесплатная, пока автор не назначит цену.</summary>
    [HttpPost]
    [Authorize]
    public async Task<ActionResult<GenericResponse<ListingDto>>> Publish(CreateListingDto dto, CancellationToken cancellationToken) =>
        ToResponse(await listingService.PublishAsync(UserId!, dto, cancellationToken));

    /// <summary>Меняет название, описание, условия и метки своей публикации.</summary>
    [HttpPut("{id:guid}")]
    [Authorize]
    public async Task<ActionResult<GenericResponse<ListingDto>>> Update(
        Guid id, UpdateListingDto dto, CancellationToken cancellationToken) =>
        ToResponse(await listingService.UpdateAsync(id, UserId!, dto, cancellationToken));

    /// <summary>Назначает цену. Доступно только автору, которого подтвердил администратор.</summary>
    [HttpPut("{id:guid}/price")]
    [Authorize(Policy = WebApiRegistration.VerifiedAuthorPolicy)]
    public async Task<ActionResult<GenericResponse<ListingDto>>> SetPrice(
        Guid id, SetPriceDto dto, CancellationToken cancellationToken) =>
        ToResponse(await listingService.SetPriceAsync(id, UserId!, dto, cancellationToken));

    /// <summary>Снимает свою публикацию навсегда. Скопированные проекты остаются у их владельцев.</summary>
    [HttpDelete("{id:guid}")]
    [Authorize]
    public async Task<ActionResult<GenericResponse<Guid>>> Remove(Guid id, CancellationToken cancellationToken) =>
        ToResponse(await listingService.RemoveAsync(id, UserId!, cancellationToken));

    /// <summary>Скрывает публикацию или возвращает её.</summary>
    [HttpPut("{id:guid}/visibility")]
    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Manager}")]
    public async Task<ActionResult<GenericResponse<ListingDto>>> SetVisibility(
        Guid id, SetVisibilityDto dto, CancellationToken cancellationToken) =>
        ToResponse(await listingService.SetVisibilityAsync(id, dto.IsVisible!.Value, cancellationToken));

    /// <summary>Поместится ли дом на участке с отступами от границ. Дом можно повернуть на 90°.</summary>
    [HttpPost("{id:guid}/fit-check")]
    public async Task<ActionResult<GenericResponse<FitCheckResultDto>>> CheckFit(
        Guid id, FitCheckDto dto, CancellationToken cancellationToken) =>
        ToResponse(await catalog.CheckFitAsync(id, UserId, IsModerator, dto, cancellationToken));

    /// <summary>Копирует проект к себе. Для платного нужна одобренная заявка.</summary>
    [HttpPost("{id:guid}/copy")]
    [EnableRateLimiting(WebApiRegistration.SavePolicy)]
    [Authorize]
    public async Task<ActionResult<GenericResponse<CreatedProjectDto>>> Copy(Guid id, CancellationToken cancellationToken) =>
        ToResponse(await accessRequests.CopyAsync(id, UserId!, cancellationToken));

    /// <summary>Заявка на платный проект.</summary>
    [HttpPost("{id:guid}/requests")]
    [Authorize]
    public async Task<ActionResult<GenericResponse<AccessRequestDto>>> CreateRequest(
        Guid id, CreateAccessRequestDto dto, CancellationToken cancellationToken) =>
        ToResponse(await accessRequests.CreateAsync(id, UserId!, dto, cancellationToken));

    /// <summary>Автор одобряет или отклоняет заявку. Решение можно изменить.</summary>
    [HttpPut("{id:guid}/requests/{buyerId}")]
    [Authorize]
    public async Task<ActionResult<GenericResponse<AccessRequestDto>>> DecideRequest(
        Guid id, string buyerId, DecideAccessRequestDto dto, CancellationToken cancellationToken) =>
        ToResponse(await accessRequests.DecideAsync(id, buyerId, UserId!, dto.IsApproved!.Value, cancellationToken));

    private bool IsModerator => User.IsInRole(RoleNames.Manager) || User.IsInRole(RoleNames.Admin);
}
