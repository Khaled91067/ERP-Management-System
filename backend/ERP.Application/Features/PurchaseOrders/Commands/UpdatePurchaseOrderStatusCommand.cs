namespace ERP.Application.Features.PurchaseOrders.Commands;

public sealed record UpdatePurchaseOrderStatusCommand(
    int Id,
    string Status,
    string? RowVersion = null) : IRequest<bool>;
