using AutoMapper;
using HomeVision.Application.DTOs;
using HomeVision.Application.Interfaces;
using HomeVision.Application.Responses;

namespace HomeVision.Application.Services;

public interface IRoomTypeService
{
    Task<GenericResponse<List<RoomTypeDto>>> GetAllAsync(CancellationToken cancellationToken);
}

public class RoomTypeService(IRoomTypeRepository repository, IMapper mapper) : IRoomTypeService
{
    public async Task<GenericResponse<List<RoomTypeDto>>> GetAllAsync(CancellationToken cancellationToken)
    {
        var types = await repository.GetAllAsync(cancellationToken);
        return GenericResponse<List<RoomTypeDto>>.Ok(mapper.Map<List<RoomTypeDto>>(types));
    }
}
