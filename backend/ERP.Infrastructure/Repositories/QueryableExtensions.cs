namespace ERP.Infrastructure.Repositories;

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Models;

using Microsoft.EntityFrameworkCore;

internal static class QueryableExtensions
{
    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(
        this IQueryable<T> query,
        QueryOptions<T>? options,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default) where T : class
    {
        (page, pageSize) = PagedResult<T>.NormalizePaging(page, pageSize);

        if (options?.OrderBy is null)
        {
            throw new InvalidOperationException("Paged queries require an OrderBy clause.");
        }

        foreach (var filter in options.Filters)
        {
            query = query.Where(filter);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await options.OrderBy(query)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<T>(items, totalCount, page, pageSize);
    }
}
