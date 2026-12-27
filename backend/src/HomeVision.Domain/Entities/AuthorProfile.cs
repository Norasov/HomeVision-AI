namespace HomeVision.Domain.Entities;

/// <summary>Профиль автора публикаций. Есть не у каждого пользователя.</summary>
public class AuthorProfile
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Bio { get; set; } = "";
}
