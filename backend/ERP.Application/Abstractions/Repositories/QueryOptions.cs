namespace ERP.Application.Abstractions.Repositories;

using System.Linq.Expressions;

public class QueryOptions<T> where T : class
{
    public List<Expression<Func<T, bool>>> Filters { get; set; } = [];

    public List<Expression<Func<T, object?>>> Includes { get; set; } = [];

    public bool AsNoTracking { get; set; }

    public Func<IQueryable<T>, IOrderedQueryable<T>>? OrderBy { get; set; }
}
