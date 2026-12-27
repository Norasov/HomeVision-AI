using System.ComponentModel.DataAnnotations;
using HomeVision.Application.DTOs;
using HomeVision.Application.Generation;
using HomeVision.Application.Interfaces;
using HomeVision.Application.Responses;
using HomeVision.Domain.Entities;
using HomeVision.Domain.Planning;
using Microsoft.Extensions.Logging;

namespace HomeVision.Application.Services;

/// <summary>Предлагает анкету по словам человека. Ответ модели проверяется теми же правилами, что и ручная анкета (ИИ-03).</summary>
public class AssistantService(
    IAiService ai, IRoomTypeRepository roomTypes, GenerationSettings settings, ILogger<AssistantService> logger) : IAssistantService
{
    public async Task<GenericResponse<AssistantReplyDto>> SendAsync(AssistantMessageDto dto, CancellationToken cancellationToken)
    {
        var types = await roomTypes.GetAllAsync(cancellationToken);
        if (await ai.ProposeAsync(dto.Message!, dto.Brief, types, cancellationToken) is not { } reply)
            return Unavailable();

        // Неверное значение от модели человек исправить не может, поэтому такую анкету не предлагаем
        if (reply.Brief is not null && !IsValid(reply.Brief, types))
        {
            logger.LogWarning("Assistant proposed an invalid brief");
            return Unavailable();
        }

        return GenericResponse<AssistantReplyDto>.Ok(new AssistantReplyDto
        {
            Brief = reply.Brief,
            Question = reply.Question ?? "",
            Problems = reply.Brief is null ? [] : FindProblems(reply.Brief, types)
        });
    }

    /// <summary>Незаполненные поля в разговоре — обычное дело. Их список помогает понять, можно ли уже запускать генератор.</summary>
    private IReadOnlyList<string> FindProblems(BriefDto brief, List<RoomType> types) => brief.Mode == PlanMode.House
        ? HouseBriefFactory.Create(brief, types, settings).Errors
        : BriefFactory.CreateApartment(brief, types).Errors;

    private static bool IsValid(BriefDto brief, List<RoomType> types)
    {
        // Validator не заходит во вложенные объекты, поэтому они перечислены
        object?[] parts =
        [
            brief, brief.Apartment, brief.Site, brief.House, brief.Outdoor?.GarageSpaces, brief.Outdoor?.CanopySpaces,
            brief.Outdoor?.Terrace, brief.Outdoor?.Pool, .. brief.Rooms ?? []
        ];
        return parts.OfType<object>().All(p => Validator.TryValidateObject(p, new ValidationContext(p), null, validateAllProperties: true))
            && (brief.Rooms is null || brief.Rooms.TrueForAll(r => r is not null && types.Exists(t => t.Code == r.Type)));
    }

    private static GenericResponse<AssistantReplyDto> Unavailable() =>
        GenericResponse<AssistantReplyDto>.Fail(503, "Помощник сейчас недоступен. Заполните анкету вручную или повторите позже.");
}
