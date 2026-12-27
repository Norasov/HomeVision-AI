using Microsoft.AspNetCore.Identity;

namespace HomeVision.Infrastructure.Identity;

/// <summary>Тексты тех ошибок Identity, которые может увидеть пользователь.</summary>
public class RussianIdentityErrorDescriber : IdentityErrorDescriber
{
    private const string EmailTaken = "Адрес почты уже зарегистрирован.";

    public override IdentityError PasswordTooShort(int length) =>
        Create(nameof(PasswordTooShort), $"Пароль должен быть не короче {length} символов.");

    public override IdentityError PasswordRequiresDigit() =>
        Create(nameof(PasswordRequiresDigit), "В пароле должна быть хотя бы одна цифра.");

    public override IdentityError InvalidEmail(string? email) =>
        Create(nameof(InvalidEmail), "Поле email: неверный адрес почты.");

    // Имя пользователя у нас — это почта, поэтому Identity сообщает о повторе дважды
    public override IdentityError DuplicateEmail(string email) => Create(nameof(DuplicateEmail), EmailTaken);

    public override IdentityError DuplicateUserName(string userName) => Create(nameof(DuplicateUserName), EmailTaken);

    private static IdentityError Create(string code, string description) => new() { Code = code, Description = description };
}
