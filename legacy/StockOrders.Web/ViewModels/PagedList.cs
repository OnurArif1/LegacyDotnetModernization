using System;
using System.Collections.Generic;
using System.Linq;

namespace StockOrders.Web.ViewModels
{
    /// <summary>Paging details used by the shared pager view.</summary>
    public interface IPagedList
    {
        int Page { get; }
        int TotalPages { get; }
        int TotalCount { get; }
    }

    public class PagedList<T> : IPagedList
    {
        public List<T> Items { get; private set; }
        public int Page { get; private set; }
        public int TotalPages { get; private set; }
        public int TotalCount { get; private set; }

        public static PagedList<T> Create(IQueryable<T> query, int page, int pageSize)
        {
            var totalCount = query.Count();
            var totalPages = Math.Max(1, (totalCount + pageSize - 1) / pageSize);
            page = Math.Min(Math.Max(1, page), totalPages);

            return new PagedList<T>
            {
                Items = query.Skip((page - 1) * pageSize).Take(pageSize).ToList(),
                Page = page,
                TotalPages = totalPages,
                TotalCount = totalCount
            };
        }
    }
}
