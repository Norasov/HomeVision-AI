using HomeVision.Application.DTOs;
using HomeVision.Application.Security;
using HomeVision.Infrastructure.Data;

namespace HomeVision.Infrastructure.Identity;

internal static class UserQueries
{
    /// <summary>Пользователь вместе с ролями, подтверждением и профилем автора одним запросом.</summary>
    public static IQueryable<UserDto> QueryUsers(this AppDbContext context) => context.Users.Select(u => new UserDto
    {
        Id = u.Id,
        Email = u.Email!,
        FullName = u.FullName,
        CreatedAt = u.CreatedAt,
        Roles = context.UserRoles
            .Where(link => link.UserId == u.Id)
            .Join(context.Roles, link => link.RoleId, role => role.Id, (link, role) => role.Name!)
            .OrderBy(name => name)
            .ToList(),
        IsVerified = context.UserClaims.Any(
            c => c.UserId == u.Id && c.ClaimType == ClaimNames.IsVerified && c.ClaimValue == "true"),
        DisplayName = context.AuthorProfiles.Where(p => p.UserId == u.Id).Select(p => p.DisplayName).FirstOrDefault(),
        Bio = context.AuthorProfiles.Where(p => p.UserId == u.Id).Select(p => p.Bio).FirstOrDefault()
    });
}
