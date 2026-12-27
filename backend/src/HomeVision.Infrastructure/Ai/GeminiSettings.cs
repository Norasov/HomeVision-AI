namespace HomeVision.Infrastructure.Ai;

/// <summary>Без ключа приложение работает, а помощник отвечает 503.</summary>
public record GeminiSettings(string ApiKey, string Model);
