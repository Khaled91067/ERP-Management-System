namespace ERP.Infrastructure.Repositories;

using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Models;
using ERP.Domain.Purchasing.Suppliers;
using ERP.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

public sealed class SupplierRepository : GenericRepository<Supplier>, ISupplierRepository
{
    public SupplierRepository(AppDbContext context) : base(context)
    {
    }

    public Task<bool> HasPurchaseOrdersAsync(int supplierId, CancellationToken cancellationToken = default) =>
        _context.PurchaseOrders.AnyAsync(po => po.SupplierId == supplierId, cancellationToken);

    public Task<PagedResult<Supplier>> GetPagedBySearchAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var options = new QueryOptions<Supplier>
        {
            AsNoTracking = true,
            OrderBy = q => q.OrderBy(s => s.CompanyName).ThenBy(s => s.Id)
        };

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            options.Filters.Add(s =>
                s.CompanyName.Contains(term) ||
                s.ContactName.Contains(term) ||
                ((string)(object)s.Email).Contains(term));
        }

        return GetPagedAsync(options, page, pageSize, cancellationToken);
    }
}
