namespace ERP.Application.Abstractions.Repositories;

using ERP.Domain.Purchasing.PurchaseOrders;

public interface IPurchaseOrderRepository : IGenericRepository<PurchaseOrder>
{
    Task<PurchaseOrder?> GetByIdWithLinesAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<PurchaseOrder?> GetByIdWithLinesNoTrackingAsync(
        int id,
        CancellationToken cancellationToken = default);
}
