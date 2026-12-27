using System.ComponentModel.DataAnnotations;

namespace HomeVision.Application.DTOs;

/// <summary>Роли здесь нет намеренно: новый пользователь всегда Customer (Б-02).</summary>
public class RegisterDto
{
    [Required(ErrorMessage = "Поле email обязательно.")]
    [EmailAddress(ErrorMessage = "Поле email: неверный адрес почты.")]
    [MaxLength(254, ErrorMessage = "Поле email: не больше 254 символов.")]
    public string? Email { get; init; }

    // Длину и состав пароля проверяет Identity: те же правила нужны и при сбросе пароля
    [Required(ErrorMessage = "Поле password обязательно.")]
    [MaxLength(100, ErrorMessage = "Поле password: не больше 100 символов.")]
    public string? Password { get; init; }

    [Required(ErrorMessage = "Поле fullName обязательно.")]
    [MaxLength(100, ErrorMessage = "Поле fullName: не больше 100 символов.")]
    public string? FullName { get; init; }
}

public class LoginDto
{
    [Required(ErrorMessage = "Поле email обязательно.")]
    [MaxLength(254, ErrorMessage = "Поле email: не больше 254 символов.")]
    public string? Email { get; init; }

    [Required(ErrorMessage = "Поле password обязательно.")]
    [MaxLength(100, ErrorMessage = "Поле password: не больше 100 символов.")]
    public string? Password { get; init; }
}

public class ForgotPasswordDto
{
    [Required(ErrorMessage = "Поле email обязательно.")]
    [MaxLength(254, ErrorMessage = "Поле email: не больше 254 символов.")]
    public string? Email { get; init; }
}

/// <summary>userId и token приходят в ссылке из письма.</summary>
public class ResetPasswordDto
{
    [Required(ErrorMessage = "Поле userId обязательно.")]
    public string? UserId { get; init; }

    [Required(ErrorMessage = "Поле token обязательно.")]
    public string? Token { get; init; }

    [Required(ErrorMessage = "Поле newPassword обязательно.")]
    [MaxLength(100, ErrorMessage = "Поле newPassword: не больше 100 символов.")]
    public string? NewPassword { get; init; }
}

public class LoginResponse
{
    public string Token { get; init; } = "";
    public DateTime ExpiresAt { get; init; }
    public UserDto User { get; init; } = new();
}

public class UserDto
{
    public string Id { get; init; } = "";
    public string Email { get; init; } = "";
    public string FullName { get; init; } = "";
    public DateTime CreatedAt { get; init; }
    public List<string> Roles { get; init; } = [];

    /// <summary>Подтверждённый автор: может назначать цену.</summary>
    public bool IsVerified { get; init; }

    /// <summary>Имя и описание автора публикаций. Пустые, пока профиль автора не заполнен.</summary>
    public string? DisplayName { get; init; }
    public string? Bio { get; init; }
}

public class UpdateProfileDto
{
    [Required(ErrorMessage = "Поле fullName обязательно.")]
    [MaxLength(100, ErrorMessage = "Поле fullName: не больше 100 символов.")]
    public string? FullName { get; init; }

    /// <summary>Имя автора в маркетплейсе. Если его не передать, профиль автора не меняется.</summary>
    [MaxLength(100, ErrorMessage = "Поле displayName: не больше 100 символов.")]
    public string? DisplayName { get; init; }

    [MaxLength(1000, ErrorMessage = "Поле bio: не больше 1000 символов.")]
    public string? Bio { get; init; }
}

public class SetRolesDto
{
    /// <summary>Полный список ролей пользователя: остальные снимаются.</summary>
    [Required(ErrorMessage = "Поле roles обязательно.")]
    [MinLength(1, ErrorMessage = "Поле roles: нужна хотя бы одна роль.")]
    public List<string>? Roles { get; init; }
}

public class SetVerificationDto
{
    [Required(ErrorMessage = "Поле isVerified обязательно.")]
    public bool? IsVerified { get; init; }
}

/// <summary>Человек, которого проверил Google. Key — его постоянный Id в Google.</summary>
public record ExternalUserDto(string Key, string Email, string Name);

/// <summary>Одноразовый код из адреса страницы, на которую вернулся браузер.</summary>
public class ExchangeCodeDto
{
    [Required(ErrorMessage = "Поле code обязательно.")]
    [MaxLength(100, ErrorMessage = "Поле code: не больше 100 символов.")]
    public string? Code { get; init; }
}
