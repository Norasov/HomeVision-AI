using Asp.Versioning;
using HomeVision.Application.DTOs;
using HomeVision.Application.Responses;
using HomeVision.Application.Services;
using HomeVision.WebApi.Extensions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HomeVision.WebApi.Controllers.V1;

[ApiVersion("1.0")]
public class RunsController(IRunService runService) : ApiControllerBase
{
    /// <summary>Создаёт до трёх вариантов по анкете. Подходит и для квартиры, и для дома.</summary>
    [HttpPost]
    [EnableRateLimiting(WebApiRegistration.GenerationPolicy)]
    public async Task<ActionResult<GenericResponse<GenerationRunDto>>> Create(BriefDto brief, CancellationToken cancellationToken) =>
        ToResponse(await runService.CreateAsync(brief, UserId, cancellationToken));

    /// <summary>Результат запуска. Запуск вошедшего пользователя виден только ему.</summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GenericResponse<GenerationRunDto>>> GetById(Guid id, CancellationToken cancellationToken) =>
        ToResponse(await runService.GetAsync(id, UserId, cancellationToken));
}
