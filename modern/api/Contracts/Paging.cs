using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace StockOrders.Api.Contracts;

public record PageQuery
{
    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, 100)]
    public int PageSize { get; init; } = 20;
}

public record ProductQuery : PageQuery
{
    /// <summary>Part of a product name or SKU.</summary>
    [StringLength(150)]
    public string? Search { get; init; }
}

public record PagedResult<T>(List<T> Items, int Page, int PageSize, int TotalPages, int TotalCount);

public static class PagingExtensions
{
    /// <summary>Loads one page. A page number past the end returns the last page.</summary>
    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(
        this IQueryable<T> query, PageQuery paging, CancellationToken cancellationToken)
    {
        var totalCount = await query.CountAsync(cancellationToken);
        var totalPages = Math.Max(1, (totalCount + paging.PageSize - 1) / paging.PageSize);
        var page = Math.Min(paging.Page, totalPages);
        var items = await query
            .Skip((page - 1) * paging.PageSize)
            .Take(paging.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<T>(items, page, paging.PageSize, totalPages, totalCount);
    }
}
