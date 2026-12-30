using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace HomeVision.WebApi.Tests;

/// <summary>Один запуск генератора на все тесты проектов: он долгий, и число запусков в минуту ограничено.</summary>
public class ProjectApiFactory : ApiFactory
{
    private readonly Lazy<Task<JsonNode>> _run;
    private readonly Lazy<Task<JsonNode>> _houseRun;

    public ProjectApiFactory()
    {
        _run = new Lazy<Task<JsonNode>>(() => CreateRunAsync(
            new { mode = "apartment", apartment = new { totalAreaM2 = 65 }, seed = "1" }));
        _houseRun = new Lazy<Task<JsonNode>>(() => CreateRunAsync(new
        {
            mode = "house",
            site = new { widthMm = 20_000, lengthMm = 30_000 },
            house = new { floors = 1, totalAreaM2 = 100 },
            seed = "1"
        }));
    }

    public Task<JsonNode> GetRunAsync() => _run.Value;

    /// <summary>Дом: только у него бывает оформление фасада.</summary>
    public Task<JsonNode> GetHouseRunAsync() => _houseRun.Value;

    private async Task<JsonNode> CreateRunAsync(object brief)
    {
        var response = await CreateClient().PostAsJsonAsync("/api/v1/runs", brief);
        return (await JsonAssert.GenericResponseAsync(response, HttpStatusCode.OK))["data"]!;
    }
}
