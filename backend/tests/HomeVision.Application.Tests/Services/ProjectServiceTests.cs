using AutoMapper;
using HomeVision.Application.DTOs;
using HomeVision.Application.Interfaces;
using HomeVision.Application.Mapping;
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

    // Старый клиент оформление не присылает
    [Fact]
    public async Task Create_RequestWithoutAppearance_SavesLegacyLook()
    {
        // Arrange
        Project? saved = null;
        var run = new GenerationRun { Id = Guid.NewGuid(), Variants = [ControlApartment.Create()] };
        _runs.Setup(r => r.FindAsync(run.Id, It.IsAny<CancellationToken>())).ReturnsAsync(run);
        _projects.Setup(r => r.Add(It.IsAny<Project>())).Callback<Project>(p => saved = p);

        // Act
        var response = await CreateService().CreateAsync(
            new CreateProjectDto { Title = "Квартира", RunId = run.Id, VariantNumber = 1 }, userId: null, CancellationToken.None);

        // Assert
        Assert.Equal(201, response.Code);
        var version = Assert.Single(saved!.Versions);
        Assert.Null(version.Appearance);
        Assert.False(version.IsDerivedFromListing);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AddAppearanceVersion_ChangeOrReset_CopiesEverythingElse(bool isReset)
    {
        // Arrange
        var (project, source, key) = ArrangeHouse();
        var dto = new AddAppearanceVersionDto { SourceVersionNumber = 1, Revision = 4, Appearance = isReset ? null : Modern() };

        // Act
        var response = await CreateService().AddAppearanceVersionAsync(project.Id, new ProjectAccess(null, key), dto, CancellationToken.None);

        // Assert
        Assert.Equal((201, 5, 3), (response.Code, response.Data!.Revision, response.Data.CurrentVersionNumber));
        Assert.Equal(isReset ? null : "modern", response.Data.Appearance?.StyleId);
        var version = Assert.Single(project.Versions);
        Assert.Equal((3, source.RunId, source.SchemaVersion, true), (version.Number, version.RunId, version.SchemaVersion, version.IsDerivedFromListing));
        Assert.Same(source.Plan, version.Plan);
        Assert.Same(source.Brief, version.Brief);
        Assert.Equal("brick", source.Appearance!.StyleId);
        _runs.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(1, 4, "castle", 400)]
    [InlineData(9, 4, "modern", 404)]
    [InlineData(1, 3, "modern", 409)]
    public async Task AddAppearanceVersion_WrongRequest_SavesNothing(int sourceNumber, int revision, string styleId, int code)
    {
        // Arrange
        var (project, _, key) = ArrangeHouse();
        var dto = new AddAppearanceVersionDto { SourceVersionNumber = sourceNumber, Revision = revision, Appearance = Modern(styleId) };

        // Act
        var response = await CreateService().AddAppearanceVersionAsync(project.Id, new ProjectAccess(null, key), dto, CancellationToken.None);

        // Assert
        Assert.Equal((code, false), (response.Code, response.Success));
        Assert.Equal((4, 2), (project.Revision, project.CurrentVersionNumber));
        Assert.Empty(project.Versions);
        _projects.Verify(r => r.TrySaveAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>Проект с двумя версиями. Первая получена копированием чужой публикации.</summary>
    private (Project Project, ProjectVersion Source, string Key) ArrangeHouse()
    {
        var key = DraftKey.Create();
        var project = new Project { Id = Guid.NewGuid(), DraftKeyHash = DraftKey.GetHash(key), Revision = 4, CurrentVersionNumber = 2 };
        var source = new ProjectVersion
        {
            RunId = Guid.NewGuid(),
            Number = 1,
            Brief = Generation.TestBriefs.CreateHouse(Generation.TestBriefs.ControlHouse()),
            Plan = ControlApartment.Create() with
            {
                Mode = PlanMode.House,
                HouseOffset = new Point(1000, 5000),
                Site = new SitePlan(20_000, 30_000, Side.South, [], [])
            },
            Appearance = new Appearance(1, 1, "brick", "red", 1, "gable", "", 500, 450, "", "", "", "", "", "", "", ""),
            IsDerivedFromListing = true,
            SchemaVersion = 1
        };
        _projects.Setup(r => r.FindAsync(project.Id, It.IsAny<CancellationToken>())).ReturnsAsync(project);
        _projects.Setup(r => r.FindVersionAsync(project.Id, 1, It.IsAny<CancellationToken>())).ReturnsAsync(source);
        _projects.Setup(r => r.FindVersionAsync(project.Id, 3, It.IsAny<CancellationToken>())).ReturnsAsync(() => project.Versions.Single());
        _projects.Setup(r => r.TrySaveAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        return (project, source, key);
    }

    private static AppearanceDto Modern(string styleId = "modern") => new()
    {
        SchemaVersion = 1,
        CatalogVersion = 1,
        StyleId = styleId,
        VariantId = "white",
        AppearanceSeed = 0,
        RoofType = "flat",
        RoofMaterialId = "modern-white",
        RisePer1000 = 0,
        OverhangMm = 450,
        WallMaterialId = "modern-white",
        AccentMaterialId = "modern-white",
        BaseMaterialId = "modern-white",
        FrameId = "modern-white",
        TrimId = "modern-white",
        EntranceId = "modern-white",
        LightingId = "bar",
        DetailVariantId = "modern-white"
    };

    private ProjectService CreateService() => new(
        _projects.Object, _runs.Object, new AppearanceCatalog(),
        new MapperConfiguration(c => c.AddMaps(typeof(ProjectProfile).Assembly), NullLoggerFactory.Instance).CreateMapper(),
        NullLogger<ProjectService>.Instance);
}
