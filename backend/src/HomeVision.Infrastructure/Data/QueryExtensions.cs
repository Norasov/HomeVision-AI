using HomeVision.Application.DTOs;
using HomeVision.Application.Responses;
using HomeVision.Domain.Planning;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HomeVision.Infrastructure.Data;

internal static class QueryExtensions
{
    // Обращение appearance.StyleId прямо в запросе Npgsql превращает в appearance->>'StyleId', а в JSON ключ
    // записан как styleId, и ответ был бы пустым. Метод он не переводит, поэтому столбец читает конвертер
    public static string? GetStyleId(Appearance? appearance) => appearance?.StyleId;

    public static string? GetVariantId(Appearance? appearance) => appearance?.VariantId;

    /// <summary>Считает записи и читает одну страницу. Тип IOrderedQueryable не даёт забыть сортировку (API-16).</summary>
    public static async Task<PagedResponse<List<T>>> ToPagedResponseAsync<T>(
        this IOrderedQueryable<T> query, PageQuery page, CancellationToken cancellationToken)
    {
        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((page.PageNumber - 1) * page.PageSize)
            .Take(page.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResponse<List<T>>
        {
            Success = true,
            Code = 200,
            Message = "Success",
            Data = items,
            PageNumber = page.PageNumber,
            PageSize = page.PageSize,
            TotalRecords = total
        };
    }

    /// <summary>Сохраняет изменения. Возвращает false, если те же данные успел изменить другой запрос.</summary>
    public static async Task<bool> TrySaveAsync(this AppDbContext context, CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
        // Два запроса одновременно добавили одно и то же: номер версии, метку или заявку
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return false;
        }
    }

    public static bool IsUniqueViolation(this DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}
