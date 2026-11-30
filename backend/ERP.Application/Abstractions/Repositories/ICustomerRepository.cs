
namespace ERP.Application.Abstractions.Repositories;

using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Common.Models;
using ERP.Domain.Sales.Customers;

public interface ICustomerRepository : IGenericRepository<Customer>
{
    Task<bool> HasOrdersOrInvoicesAsync(
        int customerId,
        CancellationToken cancellationToken = default);

    Task<PagedResult<Customer>> GetPagedBySearchAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}

