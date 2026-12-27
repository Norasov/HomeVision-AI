using HomeVision.Application.DTOs;
using HomeVision.Application.Responses;

namespace HomeVision.Application.Interfaces;

/// <summary>Одноразовые коды входа через Google. Действуют 1 минуту (Б-23).</summary>
public interface IExternalCodeService
{
    /// <summary>Возвращает null, если код негде сохранить: Redis недоступен (К-05).</summary>
    Task<string?> CreateAsync(string userId, CancellationToken cancellationToken);

    /// <summary>Меняет код на JWT. Второй раз тот же код не сработает.</summary>
    Task<GenericResponse<LoginResponse>> ExchangeAsync(ExchangeCodeDto dto, CancellationToken cancellationToken);
}
