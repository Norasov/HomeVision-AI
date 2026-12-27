using HomeVision.Application.DTOs;
using HomeVision.Application.Responses;

namespace HomeVision.Application.Interfaces;

public interface IUserAdminService
{
    Task<GenericResponse<List<UserDto>>> GetUsersAsync(PageQuery page, CancellationToken cancellationToken);

    Task<GenericResponse<UserDto>> SetRolesAsync(string userId, SetRolesDto dto, CancellationToken cancellationToken);

    Task<GenericResponse<UserDto>> SetVerificationAsync(string userId, SetVerificationDto dto, CancellationToken cancellationToken);
}
