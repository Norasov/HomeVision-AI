using Microsoft.AspNetCore.Identity;

namespace HomeVision.Infrastructure.Identity;

/// <summary>Требует букву любого алфавита и регистра (Б-03). В самом Identity есть только отдельные правила для a–z и A–Z.</summary>
public class LetterPasswordValidator : IPasswordValidator<AppUser>
{
    public Task<IdentityResult> ValidateAsync(UserManager<AppUser> manager, AppUser user, string? password) =>
        Task.FromResult(password?.Any(char.IsLetter) == true
            ? IdentityResult.Success
            : IdentityResult.Failed(new IdentityError
            {
                Code = "PasswordRequiresLetter",
                Description = "В пароле должна быть хотя бы одна буква."
            }));
}
