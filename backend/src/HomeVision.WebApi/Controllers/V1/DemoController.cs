using Asp.Versioning;
using HomeVision.Application.DTOs;
using HomeVision.Application.Responses;
using HomeVision.Application.Services;
using HomeVision.WebApi.Extensions;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;

namespace HomeVision.WebApi.Controllers.V1;

[ApiVersion("1.0")]
public class DemoController(IDemoService demoService) : ApiControllerBase
{
    /// <summary>Контрольная квартира из приложения А.</summary>
    [HttpGet("apartment")]
    [EnableCors(WebApiRegistration.PublicReadPolicy)]
    public ActionResult<GenericResponse<PlanDto>> GetApartment() => ToResponse(demoService.GetApartment());
}
