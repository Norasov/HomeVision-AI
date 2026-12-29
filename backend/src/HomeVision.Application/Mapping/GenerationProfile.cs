using AutoMapper;
using HomeVision.Application.DTOs;
using HomeVision.Domain.Entities;
using HomeVision.Domain.Planning;

namespace HomeVision.Application.Mapping;

public class GenerationProfile : Profile
{
    public GenerationProfile()
    {
        CreateMap<RoomRequest, ConfirmedRoomDto>();
        CreateMap<SiteObjectRequest, ConfirmedSiteObjectDto>();
        CreateMap<HouseBrief, ConfirmedHouseDto>();
        CreateMap<Brief, ConfirmedBriefDto>();
        CreateMap<Conflict, ConflictDto>();
        CreateMap<PlanScore, PlanScoreDto>();

        // Номер варианта — его место в списке, начиная с 1
        CreateMap<GenerationRun, GenerationRunDto>()
            .ForMember(d => d.Variants, o => o.MapFrom((run, _, _, context) => run.Variants
                .Select((plan, i) => new VariantDto
                {
                    Number = i + 1,
                    Score = context.Mapper.Map<PlanScoreDto>(PlanScore.Create(plan)),
                    Plan = context.Mapper.Map<PlanDto>(plan)
                })
                .ToList()));
    }
}
