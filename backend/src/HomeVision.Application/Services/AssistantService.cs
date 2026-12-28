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

        var brief = reply.Brief is null ? null : KeepOneSize(KeepSkipped(reply.Brief, dto.Brief), dto.Brief);
        return GenericResponse<AssistantReplyDto>.Ok(new AssistantReplyDto
        {
            Brief = brief,
            Question = reply.Question ?? "",
            Problems = brief is null ? [] : FindProblems(brief, types)
        });
    }

    /// <summary>Модель иногда пропускает то, о чём в сообщении не было речи. Такие поля берутся из прежней анкеты.</summary>
    private static BriefDto KeepSkipped(BriefDto brief, BriefDto? previous) => brief with
    {
        Apartment = brief.Apartment ?? previous?.Apartment,
        Site = brief.Site ?? previous?.Site,
        House = brief.House ?? previous?.House,
        Residents = brief.Residents ?? previous?.Residents,
        Outdoor = brief.Outdoor ?? previous?.Outdoor,
        Rooms = brief.Rooms is { Count: > 0 } ? brief.Rooms : previous?.Rooms
    };

    /// <summary>
    /// Размер — либо площадь, либо обе стороны, а модель иногда пишет и то и другое. Остаётся то, что изменил человек.
    /// </summary>
    private static BriefDto KeepOneSize(BriefDto brief, BriefDto? previous)
    {
        var (apartment, site, house) = (brief.Apartment, brief.Site, brief.House);
        if (apartment is { TotalAreaM2: not null, WidthMm: not null, LengthMm: not null })
            apartment = IsAreaNew(apartment.TotalAreaM2, previous?.Apartment?.TotalAreaM2,
                (apartment.WidthMm, apartment.LengthMm), (previous?.Apartment?.WidthMm, previous?.Apartment?.LengthMm))
                ? apartment with { WidthMm = null, LengthMm = null }
                : apartment with { TotalAreaM2 = null };
        if (site is { AreaM2: not null, WidthMm: not null, LengthMm: not null })
            site = IsAreaNew(site.AreaM2, previous?.Site?.AreaM2,
                (site.WidthMm, site.LengthMm), (previous?.Site?.WidthMm, previous?.Site?.LengthMm))
                ? site with { WidthMm = null, LengthMm = null }
                : site with { AreaM2 = null };
        if (house is { TotalAreaM2: not null, WidthMm: not null, LengthMm: not null })
            house = IsAreaNew(house.TotalAreaM2, previous?.House?.TotalAreaM2,
                (house.WidthMm, house.LengthMm), (previous?.House?.WidthMm, previous?.House?.LengthMm))
                ? house with { WidthMm = null, LengthMm = null }
                : house with { TotalAreaM2 = null };
        return brief with { Apartment = apartment, Site = site, House = house };

        // Если новое и то и другое, стороны точнее площади
        static bool IsAreaNew(decimal? area, decimal? oldArea, (int?, int?) sides, (int?, int?) oldSides) =>
            area != oldArea && sides == oldSides;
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
