using Asp.Versioning;
using HomeVision.Application.DTOs;
using HomeVision.Application.Responses;
using HomeVision.Application.Services;
using HomeVision.WebApi.Extensions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HomeVision.WebApi.Controllers.V1;

[ApiVersion("1.0")]
public class AssistantController(IAssistantService assistantService) : ApiControllerBase
{
    /// <summary>Предлагает анкету по словам человека. Ничего не сохраняет: принятую анкету клиент отправляет в POST /runs.</summary>
    [HttpPost("messages")]
    [EnableRateLimiting(WebApiRegistration.AssistantPolicy)]
    public async Task<ActionResult<GenericResponse<AssistantReplyDto>>> Send(
        AssistantMessageDto dto, CancellationToken cancellationToken) =>
        ToResponse(await assistantService.SendAsync(dto, cancellationToken));
}
