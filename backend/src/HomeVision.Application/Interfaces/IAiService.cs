using HomeVision.Application.DTOs;
using HomeVision.Domain.Entities;

namespace HomeVision.Application.Interfaces;

/// <summary>Предложенная моделью анкета, ещё не проверенная, и следующий вопрос.</summary>
public record AiReply(BriefDto? Brief, string? Question);

/// <summary>Переводит слова человека в анкету. Поставщика модели можно заменить, не меняя сервис.</summary>
public interface IAiService
{
    /// <summary>Возвращает null, если модель недоступна, не успела ответить или ответила не по схеме (ИИ-08).</summary>
    Task<AiReply?> ProposeAsync(
        string message, BriefDto? brief, IReadOnlyList<RoomType> roomTypes, CancellationToken cancellationToken);
}
