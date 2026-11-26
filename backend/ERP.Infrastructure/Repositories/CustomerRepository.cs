namespace ERP.Infrastructure.Repositories;

using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Repositories;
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
}
