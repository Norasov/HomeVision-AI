using System.Net;
using System.Text.Json.Nodes;

namespace HomeVision.WebApi.Tests;

internal static class JsonAssert
{
    /// <summary>Проверяет статус и единый формат ответа (API-01), возвращает тело.</summary>
    public static async Task<JsonNode> GenericResponseAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        Assert.True(expected == response.StatusCode, $"{expected}, {response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        Assert.Equal((int)expected, body["code"]!.GetValue<int>());
        Assert.Equal(response.IsSuccessStatusCode, body["success"]!.GetValue<bool>());
        Assert.NotNull(body["message"]);
        Assert.NotNull(body["errors"]);
        return body;
    }
}
