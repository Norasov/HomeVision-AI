using HomeVision.Application.DTOs;

namespace HomeVision.Application.Interfaces;

/// <summary>Единственное место, где создаётся токен (Б-06).</summary>
public interface IJwtTokenService
{
    LoginResponse Create(UserDto user);
}
