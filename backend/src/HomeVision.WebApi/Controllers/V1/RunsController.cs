using Asp.Versioning;
using HomeVision.Application.DTOs;
using HomeVision.Application.Responses;
using HomeVision.WebApi.Extensions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HomeVision.WebApi.Controllers.V1;

[ApiVersion("1.0")]
public class RunsController : ApiControllerBase
{
    /// <summary>Создаёт варианты по анкете. До этапа 4 только проверяет анкету и отвечает 501.</summary>
    [HttpPost]
    [EnableRateLimiting(WebApiRegistration.GenerationPolicy)]
    public ActionResult<GenericResponse<object>> Create(BriefDto brief) => ToResponse(
        GenericResponse<object>.Fail(StatusCodes.Status501NotImplemented, "Генератор планировок ещё не готов."));
}
