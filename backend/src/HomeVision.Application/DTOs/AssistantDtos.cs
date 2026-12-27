using System.ComponentModel.DataAnnotations;

namespace HomeVision.Application.DTOs;

public class AssistantMessageDto
{
    [Required(ErrorMessage = "Поле message обязательно.")]
    [MaxLength(2000, ErrorMessage = "Поле message: не больше 2000 символов.")]
    public string? Message { get; init; }

    /// <summary>Анкета, которая сейчас у клиента. В первом сообщении её нет.</summary>
    public BriefDto? Brief { get; init; }

    /// <summary>Согласие отправить сообщение и анкету в Google Gemini.</summary>
    [AllowedValues(true, ErrorMessage = "Поле consent: нужно согласие на отправку текста в Google Gemini.")]
    public bool Consent { get; init; }
}

/// <summary>Предложение помощника. На сервере ничего не сохраняется (ИИ-04).</summary>
public class AssistantReplyDto
{
    /// <summary>Вся анкета вместе с изменениями, но без seed. Пустая, пока неизвестно, квартира это или дом.</summary>
    public BriefDto? Brief { get; init; }

    /// <summary>Следующий вопрос человеку.</summary>
    public string Question { get; init; } = "";

    /// <summary>Что исправить или дополнить, чтобы анкету принял POST /runs.</summary>
    public IReadOnlyList<string> Problems { get; init; } = [];
}
