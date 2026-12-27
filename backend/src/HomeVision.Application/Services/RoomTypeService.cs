using AutoMapper;
using HomeVision.Application.DTOs;
using HomeVision.Application.Interfaces;
using HomeVision.Application.Responses;

namespace HomeVision.Application.Services;

public interface IRoomTypeService
{
    Task<GenericResponse<List<RoomTypeDto>>> GetAllAsync(CancellationToken cancellationToken);

    Task<GenericResponse<RoomTypeDto>> UpdateAsync(Guid id, UpdateRoomTypeDto dto, CancellationToken cancellationToken);
}

public class RoomTypeService(IRoomTypeRepository repository, IMapper mapper) : IRoomTypeService
{
    public async Task<GenericResponse<List<RoomTypeDto>>> GetAllAsync(CancellationToken cancellationToken)
    {
        var types = await repository.GetAllAsync(cancellationToken);
        return GenericResponse<List<RoomTypeDto>>.Ok(mapper.Map<List<RoomTypeDto>>(types));
    }

    public async Task<GenericResponse<RoomTypeDto>> UpdateAsync(Guid id, UpdateRoomTypeDto dto, CancellationToken cancellationToken)
    {
        if (dto.MinAreaMm2 > dto.DefaultAreaMm2)
            return GenericResponse<RoomTypeDto>.Fail(400, "Поле defaultAreaMm2 не может быть меньше minAreaMm2.");

        var type = await repository.FindAsync(id, cancellationToken);
        if (type is null)
            return GenericResponse<RoomTypeDto>.Fail(404, "Тип комнаты не найден.");

        type.MinAreaMm2 = dto.MinAreaMm2!.Value;
        type.MinWidthMm = dto.MinWidthMm!.Value;
        type.DefaultAreaMm2 = dto.DefaultAreaMm2!.Value;
        await repository.SaveAsync(cancellationToken);
        return GenericResponse<RoomTypeDto>.Ok(mapper.Map<RoomTypeDto>(type));
    }
}
