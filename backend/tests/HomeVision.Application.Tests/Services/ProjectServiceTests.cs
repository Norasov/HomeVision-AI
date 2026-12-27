using AutoMapper;
using HomeVision.Application.DTOs;
using HomeVision.Application.Interfaces;
using HomeVision.Application.Services;
using HomeVision.Domain.Entities;
using HomeVision.Domain.Planning;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace HomeVision.Application.Tests.Services;

public class ProjectServiceTests
{
    private readonly Mock<IProjectRepository> _projects = new();
    private readonly Mock<IGenerationRunRepository> _runs = new();

    // ПТ-15: ревизия совпала, но другой запрос успел сохраниться раньше
    [Fact]
    public async Task AddVersion_RepositoryReportsRace_ReturnsConflict()
    {
        // Arrange
        var key = DraftKey.Create();
        var project = new Project { Id = Guid.NewGuid(), DraftKeyHash = DraftKey.GetHash(key), Revision = 1, CurrentVersionNumber = 1 };
        var run = new GenerationRun { Id = Guid.NewGuid(), Variants = [ControlApartment.Create()] };
        _projects.Setup(r => r.FindAsync(project.Id, It.IsAny<CancellationToken>())).ReturnsAsync(project);
        _projects.Setup(r => r.TrySaveAsync(It.IsAny<CancellationToken>())).ReturnsAsync(false);
        _runs.Setup(r => r.FindAsync(run.Id, It.IsAny<CancellationToken>())).ReturnsAsync(run);

        // Act
        var response = await CreateService().AddVersionAsync(
            project.Id, new ProjectAccess(null, key), new AddProjectVersionDto { RunId = run.Id, VariantNumber = 1, Revision = 1 }, CancellationToken.None);

        // Assert
        Assert.Equal((409, false), (response.Code, response.Success));
    }

    // Когда у проекта появится владелец, хеш ключа стирается, и ключ больше не должен подходить
    [Fact]
    public async Task Get_ProjectWithoutKeyHash_ReturnsNotFound()
    {
        // Arrange
        var project = new Project { Id = Guid.NewGuid(), OwnerId = "user", DraftKeyHash = null };
        _projects.Setup(r => r.FindAsync(project.Id, It.IsAny<CancellationToken>())).ReturnsAsync(project);

        // Act
        var response = await CreateService().GetAsync(project.Id, new ProjectAccess(null, DraftKey.Create()), CancellationToken.None);

        // Assert
        Assert.Equal(404, response.Code);
    }

    private ProjectService CreateService() =>
        new(_projects.Object, _runs.Object, Mock.Of<IMapper>(), NullLogger<ProjectService>.Instance);
}
