using System.Net.Http.Json;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using HomeVision.Application.DTOs;
using HomeVision.Application.Interfaces;
using HomeVision.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace HomeVision.Infrastructure.Ai;

/// <summary>
/// Запрос к Gemini Interactions API. Любой сбой превращается в null, а в журнал попадает только его причина:
/// текст человека и ключ туда не пишутся (Ж-03).
/// </summary>
public class GeminiService(HttpClient client, GeminiSettings settings, ILogger<GeminiService> logger) : IAiService
{
    private static readonly JsonSerializerOptions BriefOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,    // иначе каждая русская буква займёт шесть символов
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
    };

    public async Task<AiReply?> ProposeAsync(
        string message, BriefDto? brief, IReadOnlyList<RoomType> roomTypes, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            logger.LogWarning("Gemini is unavailable: Gemini:ApiKey is not set");
            return null;
        }

        try
        {
            using var request = CreateRequest(message, brief, roomTypes);
            using var response = await client.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Gemini is unavailable: status {StatusCode}", (int)response.StatusCode);
                return null;
            }

            var answer = await response.Content.ReadFromJsonAsync<Interaction>(BriefOptions, cancellationToken);
            var text = answer?.Steps?.LastOrDefault(s => s.Type == "model_output")?.Content?.FirstOrDefault(c => c.Type == "text")?.Text;
            if (answer?.Status == "completed" && text is not null)
                return JsonSerializer.Deserialize<AiReply>(text, BriefOptions);

            logger.LogWarning("Gemini returned no answer: {Status}", answer?.Status);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Gemini is unavailable: no answer in {Timeout}", client.Timeout);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            // Само исключение не пишем: в тексте JsonException бывает часть ответа
            logger.LogWarning("Gemini is unavailable: {ErrorType}", ex.GetType().Name);
        }

        return null;
    }

    private HttpRequestMessage CreateRequest(string message, BriefDto? brief, IReadOnlyList<RoomType> roomTypes)
    {
        var briefJson = JsonSerializer.SerializeToNode(brief, BriefOptions)?.AsObject();
        briefJson?.Remove("seed");    // к пожеланиям человека не относится

        var body = new JsonObject
        {
            ["model"] = settings.Model,
            ["system_instruction"] = GeminiPrompt.Instruction,
            // Слова человека лежат внутри JSON отдельно от правил (ИИ-09)
            ["input"] = new JsonObject { ["message"] = message, ["brief"] = briefJson }.ToJsonString(BriefOptions),
            ["response_format"] = new JsonObject
            {
                ["type"] = "text",
                ["mime_type"] = "application/json",
                ["schema"] = GeminiPrompt.CreateSchema(roomTypes)
            },
            ["generation_config"] = new JsonObject { ["thinking_level"] = "low" },    // ответ нужен за секунды
            ["store"] = false    // не хранить переписку на стороне Google
        };

        // Ключ — в заголовке, а не в адресе: адреса запросов попадают в журнал
        var request = new HttpRequestMessage(HttpMethod.Post, "https://generativelanguage.googleapis.com/v1beta/interactions")
        {
            Content = JsonContent.Create(body, options: BriefOptions)
        };
        request.Headers.Add("x-goog-api-key", settings.ApiKey);
        return request;
    }

    private sealed record Interaction(string? Status, List<Step>? Steps);

    private sealed record Step(string? Type, List<StepContent>? Content);

    private sealed record StepContent(string? Type, string? Text);
}
