using AutoMapper;
using HomeVision.Application.DTOs;
using HomeVision.Domain.Entities;

namespace HomeVision.Application.Mapping;

public class ProjectProfile : Profile
{
    public ProjectProfile()
    {
        // План лежит в отдельной таблице версий, его добавляет ProjectService
        CreateMap<Project, ProjectDto>().ForMember(d => d.Plan, o => o.Ignore());
        CreateMap<ProjectVersion, ProjectVersionDto>();
    }
}
