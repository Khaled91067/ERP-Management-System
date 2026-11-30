namespace ERP.Infrastructure.Repositories;

using ERP.Application.Common.Models;

public class GenericRepository<T> : IGenericRepository<T> where T : class
{
    protected readonly AppDbContext _context;
    private readonly DbSet<T> _dbSet;

    public GenericRepository(AppDbContext context)
    {
        _context = context;
        _dbSet = context.Set<T>();
    }

    public void Add(T entity)
    {
        _dbSet.Add(entity);
    }

    public void Delete(T entity)
    {
        _dbSet.Remove(entity);
    }

    public async Task<PagedResult<T>> GetPagedAsync(
        QueryOptions<T>? options = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        IQueryable<T> query = _dbSet;

        if (options is not null)
        {
            if (options.AsNoTracking)
            {
                query = query.AsNoTracking();
            }

            foreach (var include in options.Includes)
            {
                query = query.Include(include);
            }
        }

        return await query.ToPagedResultAsync(options, page, pageSize, cancellationToken);
    }

    public async Task<T?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _dbSet.FindAsync([id], cancellationToken);
    }

    public async Task<T?> GetByIdNoTrackingAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .AsNoTracking()
            .FirstOrDefaultAsync(e => EF.Property<int>(e, "Id") == id, cancellationToken);
    }

    public void Update(T entity)
    {
        _dbSet.Update(entity);
    }

    public void SetOriginalRowVersion(T entity, byte[] rowVersion)
    {
        _context.Entry(entity).Property("RowVersion").OriginalValue = rowVersion;
    }
}
