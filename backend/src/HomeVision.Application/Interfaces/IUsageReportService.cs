using HomeVision.Application.DTOs;
using HomeVision.Application.Responses;

namespace HomeVision.Application.Interfaces;

public interface IUsageReportService
{
    /// <summary>Считает итоги суток. Повторный вызов обновляет ту же запись (Ф-04).</summary>
    Task CreateAsync(DateOnly date, CancellationToken cancellationToken);

    /// <summary>Итоги текущих суток по UTC на этот момент. В базу не записываются.</summary>
    Task<GenericResponse<UsageReportDto>> GetTodayAsync(CancellationToken cancellationToken);

    Task<PagedResponse<List<UsageReportDto>>> GetPageAsync(PageQuery page, CancellationToken cancellationToken);
}
