namespace ERP.Infrastructure.Repositories;

using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Repositories;
using ERP.Domain.Purchasing.PurchaseOrders;
using ERP.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

public sealed class PurchaseOrderRepository : GenericRepository<PurchaseOrder>, IPurchaseOrderRepository
{
    public PurchaseOrderRepository(AppDbContext context) : base(context)
    {
    }

    public async Task<PurchaseOrder?> GetByIdWithLinesAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        return await _context.PurchaseOrders
            .Include(po => po.Supplier)
            .Include(po => po.PurchaseOrderLines)
                .ThenInclude(l => l.Product)
            .FirstOrDefaultAsync(po => po.Id == id, cancellationToken);
    }

    public async Task<PurchaseOrder?> GetByIdWithLinesNoTrackingAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        return await _context.PurchaseOrders
            .AsNoTracking()
            .Include(po => po.Supplier)
            .Include(po => po.PurchaseOrderLines)
                .ThenInclude(l => l.Product)
            .FirstOrDefaultAsync(po => po.Id == id, cancellationToken);
    }
}
