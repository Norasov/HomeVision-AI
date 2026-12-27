using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace HomeVision.WebApi.Tests;

/// <summary>Один запуск генератора на все тесты проектов: он долгий, и число запусков в минуту ограничено.</summary>
public class ProjectApiFactory : ApiFactory
{
    private readonly Lazy<Task<JsonNode>> _run;

    public ProjectApiFactory() => _run = new Lazy<Task<JsonNode>>(CreateRunAsync);

    public Task<JsonNode> GetRunAsync() => _run.Value;

    private async Task<JsonNode> CreateRunAsync()
    {
        var response = await CreateClient().PostAsJsonAsync(
            "/api/v1/runs", new { mode = "apartment", apartment = new { totalAreaM2 = 65 }, seed = "1" });
        return (await JsonAssert.GenericResponseAsync(response, HttpStatusCode.OK))["data"]!;
    }
}
