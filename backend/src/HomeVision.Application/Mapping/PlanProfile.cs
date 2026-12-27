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
            .ForMember(d => d.Rooms, o => o.MapFrom(s => AreaCalculator.CalculateArea(s).Value.Rooms))
            .ForMember(d => d.Stairs, o => o.MapFrom(s => AreaCalculator.CalculateArea(s).Value.Rooms
                .Where(r => r.Room.Type == RoomCodes.Stairs)));

        CreateMap<RoomArea, StairsDto>().ConvertUsing(s => ToStairs(s.Contour));

        CreateMap<SiteObject, SiteObjectDto>()
            .ForMember(d => d.X, o => o.MapFrom(s => s.Area.X))
            .ForMember(d => d.Y, o => o.MapFrom(s => s.Area.Y))
            .ForMember(d => d.WidthMm, o => o.MapFrom(s => s.Area.WidthMm))
            .ForMember(d => d.LengthMm, o => o.MapFrom(s => s.Area.LengthMm));

        // Сдвиг дома и площадь сада известны только плану целиком
        CreateMap<Plan, SitePlanDto>()
            .ForMember(d => d.WidthMm, o => o.MapFrom(s => s.Site!.WidthMm))
            .ForMember(d => d.LengthMm, o => o.MapFrom(s => s.Site!.LengthMm))
            .ForMember(d => d.EntranceSide, o => o.MapFrom(s => s.Site!.EntranceSide))
            .ForMember(d => d.Objects, o => o.MapFrom(s => s.Site!.Objects))
            .ForMember(d => d.Unmet, o => o.MapFrom(s => s.Site!.Unmet))
            .ForMember(d => d.GardenAreaMm2, o => o.MapFrom(s => SiteGeometry.GetGardenMm2(s)));

        CreateMap<Plan, PlanDto>()
            .ForMember(d => d.SchemaVersion, o => o.Ignore())
            .ForMember(d => d.Site, o => o.MapFrom(s => s.Site == null ? null : s));
    }

    private static StairsDto ToStairs(Contour contour)
    {
        var (left, top, right, bottom) = contour.Bounds;
        return new StairsDto { X = left, Y = top, WidthMm = right - left, LengthMm = bottom - top };
    }
}
