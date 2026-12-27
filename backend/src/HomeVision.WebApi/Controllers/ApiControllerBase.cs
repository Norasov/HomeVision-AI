using System.Security.Claims;
using HomeVision.Application.Responses;
using Microsoft.AspNetCore.Mvc;

namespace HomeVision.WebApi.Controllers;

[ApiController]
[Route("api/v{version:apiVersion}/[controller]")]
public abstract class ApiControllerBase : ControllerBase
{
    /// <summary>Id из токена. Пустой, если запрос пришёл от гостя.</summary>
    protected string? UserId => User.FindFirstValue(ClaimTypes.NameIdentifier);

    /// <summary>HTTP-статус берётся из поля Code, поэтому статус и тело всегда совпадают (API-01).</summary>
    protected ActionResult<GenericResponse<T>> ToResponse<T>(GenericResponse<T> response) =>
        StatusCode(response.Code, response);
}
