namespace ERP.Application.Abstractions.Repositories;

using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Common.Models;
using ERP.Domain.Purchasing.Suppliers;

public interface ISupplierRepository : IGenericRepository<Supplier>
{
    Task<bool> HasPurchaseOrdersAsync(int supplierId, CancellationToken cancellationToken = default);

    Task<PagedResult<Supplier>> GetPagedBySearchAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}
