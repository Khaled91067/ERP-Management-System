namespace ERP.Infrastructure.Repositories;

using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Models;
using ERP.Domain.Sales.Customers;
using ERP.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

public sealed class CustomerRepository : GenericRepository<Customer>, ICustomerRepository
{
    public CustomerRepository(AppDbContext context) : base(context)
    {
    }

    public async Task<bool> HasOrdersOrInvoicesAsync(
        int customerId,
        CancellationToken cancellationToken = default)
    {
        return await _context.Orders.AnyAsync(o => o.CustomerId == customerId, cancellationToken)
            || await _context.Invoices.AnyAsync(i => i.CustomerId == customerId, cancellationToken);
    }

    public Task<PagedResult<Customer>> GetPagedBySearchAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var options = new QueryOptions<Customer>
        {
            AsNoTracking = true,
            OrderBy = q => q.OrderBy(c => c.Name).ThenBy(c => c.Id)
        };

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            options.Filters.Add(x =>
                x.Name.Contains(term) ||
                ((string)(object)x.Email).Contains(term) ||
                x.Phone.Contains(term) ||
                x.TaxId.Contains(term) ||
                x.City.Contains(term));
        }

        return GetPagedAsync(options, page, pageSize, cancellationToken);
    }
}
