using Asp.Versioning;
using HomeVision.Application.DTOs;
using HomeVision.Application.Interfaces;
using HomeVision.Application.Responses;
using HomeVision.Application.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HomeVision.WebApi.Controllers.V1;

[ApiVersion("1.0")]
[Authorize(Roles = RoleNames.Admin)]
public class AdminController(IUserAdminService userAdminService) : ApiControllerBase
{
    /// <summary>Пользователи по страницам, сначала старые.</summary>
    [HttpGet("users")]
    [ProducesResponseType<PagedResponse<List<UserDto>>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<GenericResponse<List<UserDto>>>> GetUsers(
        [FromQuery] PageQuery page, CancellationToken cancellationToken) =>
        ToResponse(await userAdminService.GetUsersAsync(page, cancellationToken));

    /// <summary>Заменяет роли пользователя. Действует после его следующего входа.</summary>
    [HttpPut("users/{id}/roles")]
    public async Task<ActionResult<GenericResponse<UserDto>>> SetRoles(
        string id, SetRolesDto dto, CancellationToken cancellationToken) =>
        ToResponse(await userAdminService.SetRolesAsync(id, dto, cancellationToken));

    /// <summary>Подтверждает автора или отменяет подтверждение. Действует после его следующего входа.</summary>
    [HttpPut("users/{id}/verification")]
    public async Task<ActionResult<GenericResponse<UserDto>>> SetVerification(
        string id, SetVerificationDto dto, CancellationToken cancellationToken) =>
        ToResponse(await userAdminService.SetVerificationAsync(id, dto, cancellationToken));
}
