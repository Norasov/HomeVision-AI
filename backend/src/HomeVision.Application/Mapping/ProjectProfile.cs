using AutoMapper;
using HomeVision.Application.DTOs;
using HomeVision.Domain.Entities;
using HomeVision.Domain.Planning;

namespace HomeVision.Application.Mapping;

public class ProjectProfile : Profile
{
    public ProjectProfile()
    {
        // План и оформление лежат в отдельной таблице версий, их добавляет ProjectService
        CreateMap<Project, ProjectDto>()
            .ForMember(d => d.Plan, o => o.Ignore())
            .ForMember(d => d.Appearance, o => o.Ignore());
        CreateMap<ProjectVersion, ProjectVersionDto>();
        CreateMap<Appearance, AppearanceDto>();
    }
}
