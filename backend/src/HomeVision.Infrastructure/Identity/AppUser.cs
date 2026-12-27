using Microsoft.AspNetCore.Identity;

namespace HomeVision.Infrastructure.Identity;

/// <summary>Пользователь. Лежит здесь, а не в Domain, потому что наследует класс ASP.NET Core Identity (А-01).</summary>
public class AppUser : IdentityUser
{
    public string FullName { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}
