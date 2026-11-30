
namespace ERP.Application.Abstractions.Repositories;

public interface IGenericRepository<T> where T : class
{
    Task<T?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<T?> GetByIdNoTrackingAsync(int id, CancellationToken cancellationToken = default);
    Task<PagedResult<T>> GetPagedAsync(
        QueryOptions<T>? options = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default);
    void Add(T entity);
    void Update(T entity);
    void Delete(T entity);
    void SetOriginalRowVersion(T entity, byte[] rowVersion);
}
