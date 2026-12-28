using Asp.Versioning;
using HomeVision.Application.DTOs;
using HomeVision.Application.Interfaces;
using HomeVision.Application.Responses;
using HomeVision.Application.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HomeVision.WebApi.Controllers.V1;

/// <summary>Отдельно от AdminController: там всё доступно только роли Admin, а отчёты видит и Manager.</summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/admin/reports")]
[Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Manager}")]
public class ReportsController(IUsageReportService usageReportService) : ApiControllerBase
{
    /// <summary>Ежедневные отчёты по страницам, сначала новые.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResponse<List<UsageReportDto>>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<GenericResponse<List<UsageReportDto>>>> GetReports(
        [FromQuery] PageQuery page, CancellationToken cancellationToken) =>
        ToResponse(await usageReportService.GetPageAsync(page, cancellationToken));

    /// <summary>Итоги сегодняшнего дня (UTC) на этот момент.</summary>
    [HttpGet("today")]
    public async Task<ActionResult<GenericResponse<UsageReportDto>>> GetToday(CancellationToken cancellationToken) =>
        ToResponse(await usageReportService.GetTodayAsync(cancellationToken));
}
