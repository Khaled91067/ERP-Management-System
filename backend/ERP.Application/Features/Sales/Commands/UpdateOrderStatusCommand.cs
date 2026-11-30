namespace ERP.Application.Features.Sales.Commands;

using ERP.Domain.Sales.Orders;

public sealed record UpdateOrderStatusCommand(
    int OrderId,
    OrderStatus Status,
    string? RowVersion = null) : IRequest<bool>;
