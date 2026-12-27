using HomeVision.Application.DTOs;
using HomeVision.Application.Responses;

namespace HomeVision.Application.Interfaces;

/// <summary>Данные вошедшего пользователя и его профиль автора.</summary>
public interface IProfileService
{
    Task<GenericResponse<UserDto>> GetAsync(string userId, CancellationToken cancellationToken);

    Task<GenericResponse<UserDto>> UpdateAsync(string userId, UpdateProfileDto dto, CancellationToken cancellationToken);
}
