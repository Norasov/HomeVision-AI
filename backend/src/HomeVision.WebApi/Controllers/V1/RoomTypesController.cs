using Asp.Versioning;
using HomeVision.Application.DTOs;
using HomeVision.Application.Responses;
using HomeVision.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace HomeVision.WebApi.Controllers.V1;

[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/room-types")]    // заменяет маршрут базового класса: в адресе нужен дефис
public class RoomTypesController(IRoomTypeService roomTypeService) : ApiControllerBase
{
    /// <summary>Типы комнат и их минимальные размеры.</summary>
    [HttpGet]
    public async Task<ActionResult<GenericResponse<List<RoomTypeDto>>>> GetAll(CancellationToken cancellationToken) =>
        ToResponse(await roomTypeService.GetAllAsync(cancellationToken));
}
