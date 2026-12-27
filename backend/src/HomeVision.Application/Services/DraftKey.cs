using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace HomeVision.Application.Services;

/// <summary>Секретный ключ проекта без владельца (Б-15). В базе хранится только его SHA-256.</summary>
public static class DraftKey
{
    private const int SizeBytes = 32;

    public static string Create() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(SizeBytes));

    public static string GetHash(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

    /// <summary>Сравнивает за постоянное время. После переноса в кабинет хеша нет, и старый ключ не подходит.</summary>
    public static bool Matches(string? key, string? hash) =>
        key is not null && hash is not null
        && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(GetHash(key)), Encoding.ASCII.GetBytes(hash));
}
