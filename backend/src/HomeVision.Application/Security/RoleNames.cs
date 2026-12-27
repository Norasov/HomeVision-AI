namespace HomeVision.Application.Security;

/// <summary>Роли из раздела 1 ТЗ. Константы нужны, чтобы имя роли в атрибуте нельзя было написать с ошибкой.</summary>
public static class RoleNames
{
    public const string Customer = "Customer";
    public const string Manager = "Manager";
    public const string Admin = "Admin";

    public static readonly IReadOnlyList<string> All = [Customer, Manager, Admin];
}
