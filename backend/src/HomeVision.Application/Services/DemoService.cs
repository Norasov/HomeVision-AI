using AutoMapper;
using HomeVision.Application.DTOs;
using HomeVision.Application.Responses;
using HomeVision.Domain.Planning;

namespace HomeVision.Application.Services;

public interface IDemoService
{
    GenericResponse<PlanDto> GetApartment();
}

/// <summary>Отдаёт контрольную квартиру из приложения А.</summary>
public class DemoService(IMapper mapper) : IDemoService
{
    public GenericResponse<PlanDto> GetApartment() =>
        GenericResponse<PlanDto>.Ok(mapper.Map<PlanDto>(ControlApartment.Create()));
}
