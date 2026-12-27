namespace HomeVision.Application.Services;

/// <summary>Кто открывает проект: вошедший пользователь, гость с ключом черновика или никто из них.</summary>
public record ProjectAccess(string? UserId, string? DraftKey);
