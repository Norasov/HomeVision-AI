namespace HomeVision.Application.Responses;

/// <summary>Одна страница списка и общее число записей.</summary>
public class PagedResponse<T> : GenericResponse<T>
{
    public int PageNumber { get; init; }
    public int PageSize { get; init; }
    public int TotalRecords { get; init; }
    public int TotalPages => (int)Math.Ceiling(TotalRecords / (double)PageSize);
}
