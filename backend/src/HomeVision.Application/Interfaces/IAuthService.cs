using HomeVision.Application.DTOs;
using HomeVision.Application.Responses;

namespace HomeVision.Application.Interfaces;

public interface IAuthService
{
    Task<GenericResponse<UserDto>> RegisterAsync(RegisterDto dto, CancellationToken cancellationToken);

    Task<GenericResponse<LoginResponse>> LoginAsync(LoginDto dto, CancellationToken cancellationToken);

    Task<GenericResponse<UserDto>> GetUserAsync(string userId, CancellationToken cancellationToken);

    Task<GenericResponse<UserDto>> UpdateProfileAsync(string userId, UpdateProfileDto dto, CancellationToken cancellationToken);
}
