using HomeVision.Application.DTOs;
using HomeVision.Application.Interfaces;
using HomeVision.Application.Services;
using HomeVision.Application.Tests.Generation;
using HomeVision.Domain.Entities;
using HomeVision.Domain.Planning;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace HomeVision.Application.Tests.Services;

public class AssistantServiceTests
{
    private readonly Mock<IAiService> _ai = new();
    private readonly Mock<IRoomTypeRepository> _roomTypes = new();

    public AssistantServiceTests() =>
        _roomTypes.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync([.. TestBriefs.RoomTypes]);

    // ИИ-03: анкета проверяется той же фабрикой, что и при запуске генератора
    [Fact]
    public async Task Send_HouseWithoutSite_ReturnsBriefAndNamesMissingField()
    {
        // Arrange
        var brief = new BriefDto { Mode = PlanMode.House, House = new HouseDto { Floors = 2 } };
        SetReply(new AiReply(brief, "Какой у вас участок?"));

        // Act
        var response = await SendAsync();

        // Assert
        Assert.Equal(200, response.Code);
        Assert.Equal(brief, response.Data!.Brief);
        Assert.Equal("Какой у вас участок?", response.Data.Question);
        Assert.Contains("площадь участка", Assert.Single(response.Data.Problems));
    }

    [Fact]
    public async Task Send_CompleteBrief_HasNoProblems()
    {
        // Arrange
        SetReply(new AiReply(new BriefDto { Mode = PlanMode.Apartment, Apartment = new ApartmentDto { TotalAreaM2 = 65 } }, "Что ещё важно?"));

        // Act
        var response = await SendAsync();

        // Assert
        Assert.Equal(200, response.Code);
        Assert.Empty(response.Data!.Problems);
    }

    // Модель иногда пишет и площадь, и стороны, а анкета принимает что-то одно
    [Theory]
    [InlineData(null, null, null, null, 20_000, 30_000)]       // названы стороны, площадь модель посчитала сама
    [InlineData(600, null, null, null, 20_000, 30_000)]        // стороны новые, площадь осталась от прежней анкеты
    [InlineData(null, 20_000, 30_000, 600, null, null)]        // площадь новая, стороны остались прежними
    public async Task Send_AreaAndSidesTogether_KeepsWhatPersonChanged(
        int? oldArea, int? oldWidth, int? oldLength, int? area, int? width, int? length)
    {
        // Arrange
        var previous = new BriefDto
        {
            Mode = PlanMode.House,
            Site = new SiteDto { AreaM2 = oldArea, WidthMm = oldWidth, LengthMm = oldLength }
        };
        SetReply(new AiReply(new BriefDto
        {
            Mode = PlanMode.House,
            Site = new SiteDto { AreaM2 = 600, WidthMm = 20_000, LengthMm = 30_000 }
        }, "Что ещё важно?"));

        // Act
        var response = await SendAsync(previous);

        // Assert
        var site = response.Data!.Brief!.Site!;
        Assert.Equal((area, width, length), ((int?)site.AreaM2, site.WidthMm, site.LengthMm));
        Assert.Empty(response.Data.Problems);
    }

    // «Добавь гараж»: модель вернула только его, остальная анкета не должна пропасть
    [Fact]
    public async Task Send_ModelSkipsFields_KeepsPreviousValues()
    {
        // Arrange
        var previous = new BriefDto
        {
            Mode = PlanMode.House,
            Site = new SiteDto { WidthMm = 20_000, LengthMm = 30_000 },
            House = new HouseDto { Floors = 2, TotalAreaM2 = 200 },
            Residents = 4,
            Rooms = [new RoomRequestDto { Type = "bedroom", Count = 3 }]
        };
        var outdoor = new OutdoorDto { GarageSpaces = new SpacesDto { Value = 1 } };
        SetReply(new AiReply(new BriefDto { Mode = PlanMode.House, Outdoor = outdoor, Rooms = [] }, "Что ещё важно?"));

        // Act
        var response = await SendAsync(previous);

        // Assert
        Assert.Equal(previous with { Outdoor = outdoor }, response.Data!.Brief);
    }

    [Fact]
    public async Task Send_ApartmentAndHouseHaveBothSizes_KeepsSides()
    {
        // Arrange
        SetReply(new AiReply(new BriefDto
        {
            Mode = PlanMode.Apartment,
            Apartment = new ApartmentDto { TotalAreaM2 = 65, WidthMm = 9_000, LengthMm = 7_000 },
            House = new HouseDto { TotalAreaM2 = 200, WidthMm = 10_000, LengthMm = 10_000 }
        }, "Что ещё важно?"));

        // Act
        var response = await SendAsync(new BriefDto { Mode = PlanMode.Apartment, Apartment = new ApartmentDto { TotalAreaM2 = 65 } });

        // Assert
        var brief = response.Data!.Brief!;
        Assert.Equal((null, 9_000, 7_000), (brief.Apartment!.TotalAreaM2, brief.Apartment.WidthMm, brief.Apartment.LengthMm));
        Assert.Equal((null, 10_000, 10_000), (brief.House!.TotalAreaM2, brief.House.WidthMm, brief.House.LengthMm));
        Assert.Empty(response.Data.Problems);
    }

    [Fact]
    public async Task Send_ModeIsUnknown_ReturnsOnlyQuestion()
    {
        // Arrange
        SetReply(new AiReply(null, "Квартира или дом?"));

        // Act
        var response = await SendAsync();

        // Assert
        Assert.Equal((200, "Квартира или дом?"), (response.Code, response.Data!.Question));
        Assert.Null(response.Data.Brief);
        Assert.Empty(response.Data.Problems);
    }

    public static TheoryData<BriefDto> InvalidBriefs => new()
    {
        new BriefDto(),
        new BriefDto { Mode = PlanMode.House, House = new HouseDto { Floors = 5 } },
        new BriefDto { Mode = PlanMode.House, Residents = 99 },
        new BriefDto { Mode = PlanMode.House, Site = new SiteDto { WidthMm = -1 } },
        new BriefDto { Mode = PlanMode.House, Outdoor = new OutdoorDto { GarageSpaces = new SpacesDto { Value = 9 } } },
        new BriefDto { Mode = PlanMode.House, Outdoor = new OutdoorDto { CanopySpaces = new SpacesDto { Value = 9 } } },
        new BriefDto { Mode = PlanMode.House, Outdoor = new OutdoorDto { Pool = new SizedObjectDto { WidthMm = 1 } } },
        new BriefDto { Mode = PlanMode.House, Outdoor = new OutdoorDto { Terrace = new SizedObjectDto { WidthMm = 1 } } },
        new BriefDto { Mode = PlanMode.Apartment, Apartment = new ApartmentDto { WidthMm = 0 } },
        new BriefDto { Mode = PlanMode.Apartment, Rooms = [new RoomRequestDto { Type = "bedroom", Count = 99 }] },
        new BriefDto { Mode = PlanMode.Apartment, Rooms = [new RoomRequestDto { Type = "sauna" }] },
        new BriefDto { Mode = PlanMode.Apartment, Rooms = [null!] }
    };

    // Такую анкету нельзя предлагать человеку: он не исправит ошибку модели
    [Theory]
    [MemberData(nameof(InvalidBriefs))]
    public async Task Send_ModelBreaksRules_Returns503(BriefDto brief)
    {
        // Arrange
        SetReply(new AiReply(brief, "Вопрос"));

        // Act
        var response = await SendAsync();

        // Assert
        Assert.Equal(503, response.Code);
        Assert.Null(response.Data);
    }

    // ИИ-08
    [Fact]
    public async Task Send_ServiceUnavailable_Returns503()
    {
        // Arrange
        SetReply(null);

        // Act
        var response = await SendAsync();

        // Assert
        Assert.Equal((503, false), (response.Code, response.Success));
    }

    private void SetReply(AiReply? reply) =>
        _ai.Setup(a => a.ProposeAsync(
                It.IsAny<string>(), It.IsAny<BriefDto?>(), It.IsAny<IReadOnlyList<RoomType>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(reply);

    private Task<Responses.GenericResponse<AssistantReplyDto>> SendAsync(BriefDto? brief = null) =>
        new AssistantService(_ai.Object, _roomTypes.Object, new GenerationSettings(), NullLogger<AssistantService>.Instance)
            .SendAsync(new AssistantMessageDto { Message = "Текст", Brief = brief, Consent = true }, CancellationToken.None);
}
