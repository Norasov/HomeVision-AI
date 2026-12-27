using AutoMapper;
using HomeVision.Application.DTOs;
using HomeVision.Domain.Geometry;
using HomeVision.Domain.Planning;

namespace HomeVision.Application.Mapping;

public class PlanProfile : Profile
{
    public PlanProfile()
    {
        CreateMap<Point, PointDto>();
        CreateMap<Node, NodeDto>();
        CreateMap<Opening, OpeningDto>();

        CreateMap<Wall, WallDto>()
            .ForMember(d => d.From, o => o.MapFrom(s => s.From.Id))
            .ForMember(d => d.To, o => o.MapFrom(s => s.To.Id));

        CreateMap<RoomArea, RoomDto>()
            .ForMember(d => d.Id, o => o.MapFrom(s => s.Room.Id))
            .ForMember(d => d.Type, o => o.MapFrom(s => s.Room.Type))
            .ForMember(d => d.Name, o => o.MapFrom(s => s.Room.Name))
            .ForMember(d => d.DesiredAreaMm2, o => o.MapFrom(s => s.Room.DesiredAreaMm2))
            .ForMember(d => d.Anchor, o => o.MapFrom(s => s.Room.Anchor))
            .ForMember(d => d.Contour, o => o.MapFrom(s => s.Contour.Points));

        // Площади и контуры не хранятся в плане, они вычисляются по стенам
        CreateMap<Floor, FloorDto>()
            .ForMember(d => d.Rooms, o => o.MapFrom(s => AreaCalculator.CalculateArea(s).Value.Rooms));

        CreateMap<Plan, PlanDto>()
            .ForMember(d => d.SchemaVersion, o => o.Ignore());
    }
}
