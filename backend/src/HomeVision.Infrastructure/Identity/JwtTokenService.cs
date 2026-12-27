using System.Security.Claims;
using HomeVision.Application.DTOs;
using HomeVision.Application.Interfaces;
using HomeVision.Application.Security;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace HomeVision.Infrastructure.Identity;

public class JwtTokenService(JwtSettings settings) : IJwtTokenService
{
    public LoginResponse Create(UserDto user)
    {
        var expiresAt = DateTime.UtcNow.AddMinutes(settings.ExpireMinutes);
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = settings.Issuer,
            Audience = settings.Audience,
            Expires = expiresAt,
            SigningCredentials = new SigningCredentials(settings.Key, SecurityAlgorithms.HmacSha256),
            Subject = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id),
                new Claim(ClaimTypes.Name, user.FullName),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim(ClaimNames.IsVerified, user.IsVerified ? "true" : "false"),
                .. user.Roles.Select(role => new Claim(ClaimTypes.Role, role))
            ])
        });
        return new LoginResponse { Token = token, ExpiresAt = expiresAt, User = user };
    }
}
