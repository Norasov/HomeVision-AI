using HomeVision.Application.DTOs;

namespace HomeVision.Application.Interfaces;

/// <summary>Вход через Google (Б-23, Б-24).</summary>
public interface IExternalLoginService
{
    /// <summary>
    /// Находит или создаёт пользователя и возвращает адрес страницы сайта с одноразовым кодом или с причиной отказа.
    /// Пустой user означает, что Google человека не подтвердил.
    /// </summary>
    Task<string> CompleteAsync(ExternalUserDto? user, CancellationToken cancellationToken);
}
