using AutoMapper;
using HomeVision.Application.DTOs;
using HomeVision.Application.Interfaces;
using HomeVision.Domain.Entities;

namespace HomeVision.Application.Mapping;

public class ListingProfile : Profile
{
    public ListingProfile()
    {
        // Имя автора лежит в другой таблице (API-10), остальные поля берутся из самой публикации.
        // Полноту полей проверяет только общая карта, поэтому у вложенной стоит MemberList.None
        CreateMap<ListingWithAuthor, ListingDto>()
            .IncludeMembers(s => s.Listing)
            .ForMember(d => d.AuthorName, o => o.MapFrom(s => s.Profile!.DisplayName));
        CreateMap<Listing, ListingDto>(MemberList.None)
            .ForMember(d => d.Tags, o => o.MapFrom(s => s.Tags.Select(t => t.Name).Order()))
            .ForMember(d => d.StyleId, o => o.MapFrom(s => s.Appearance!.StyleId))
            .ForMember(d => d.VariantId, o => o.MapFrom(s => s.Appearance!.VariantId));
    }
}
