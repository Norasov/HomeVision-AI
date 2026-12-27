using Asp.Versioning;
using HomeVision.Application.DTOs;
using HomeVision.Application.Responses;
using HomeVision.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HomeVision.WebApi.Controllers.V1;

/// <summary>Заявки на платные проекты.</summary>
[ApiVersion("1.0")]
[Authorize]
public class RequestsController(IAccessRequestService accessRequests) : ApiControllerBase
{
    /// <summary>Заявки на мои публикации, новые сверху.</summary>
    [HttpGet("incoming")]
    [ProducesResponseType<PagedResponse<List<AccessRequestDto>>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<GenericResponse<List<AccessRequestDto>>>> GetIncoming(
        [FromQuery] PageQuery page, CancellationToken cancellationToken) =>
        ToResponse(await accessRequests.GetIncomingAsync(UserId!, page, cancellationToken));

    /// <summary>Мои заявки, новые сверху.</summary>
    [HttpGet("outgoing")]
    [ProducesResponseType<PagedResponse<List<AccessRequestDto>>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<GenericResponse<List<AccessRequestDto>>>> GetOutgoing(
        [FromQuery] PageQuery page, CancellationToken cancellationToken) =>
        ToResponse(await accessRequests.GetOutgoingAsync(UserId!, page, cancellationToken));
}
