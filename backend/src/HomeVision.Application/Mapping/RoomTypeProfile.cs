using AutoMapper;
using HomeVision.Application.DTOs;
using HomeVision.Domain.Entities;

namespace HomeVision.Application.Mapping;

public class RoomTypeProfile : Profile
{
    public RoomTypeProfile() => CreateMap<RoomType, RoomTypeDto>();
}
