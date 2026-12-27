using System.Buffers.Text;
using System.Security.Cryptography;
using HomeVision.Application.DTOs;
using HomeVision.Application.Interfaces;
using HomeVision.Application.Responses;
using HomeVision.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace HomeVision.Infrastructure.Identity;

/// <summary>
/// JWT не попадает в адрес страницы: браузер получает одноразовый код, а сайт меняет его на токен отдельным запросом (Б-23).
/// </summary>
public class ExternalCodeService(
    IDistributedCache cache, AppDbContext context, IJwtTokenService tokens, ILogger<ExternalCodeService> logger) : IExternalCodeService
{
    private const int CodeSizeBytes = 32;

    private static readonly DistributedCacheEntryOptions CodeTime =
        new() { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(1) };

    public async Task<string?> CreateAsync(string userId, CancellationToken cancellationToken)
    {
        var code = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(CodeSizeBytes));
        try
        {
            await cache.SetStringAsync(GetKey(code), userId, CodeTime, cancellationToken);
            return code;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            LogUnavailable(ex);
            return null;
        }
    }

    public async Task<GenericResponse<LoginResponse>> ExchangeAsync(ExchangeCodeDto dto, CancellationToken cancellationToken)
    {
        string? userId;
        try
        {
            // shortcut: два запроса с одним кодом в одно мгновение получат по токену одного и того же человека.
            // Если это станет важно, читать и удалять одной командой Redis GETDEL
            userId = await cache.GetStringAsync(GetKey(dto.Code!), cancellationToken);
            await cache.RemoveAsync(GetKey(dto.Code!), cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            LogUnavailable(ex);
            return GenericResponse<LoginResponse>.Fail(503, "Вход через Google временно недоступен. Войдите по паролю или повторите позже.");
        }

        return await context.QueryUsers().SingleOrDefaultAsync(u => u.Id == userId, cancellationToken) is { } user
            ? GenericResponse<LoginResponse>.Ok(tokens.Create(user))
            : GenericResponse<LoginResponse>.Fail(400, "Код входа устарел или уже использован. Войдите через Google ещё раз.");
    }

    private static string GetKey(string code) => $"external-code:{code}";

    private void LogUnavailable(Exception exception) =>
        logger.LogWarning("Google login is unavailable, one-time codes cannot be stored: {ErrorType}", exception.GetType().Name);
}
