namespace ERP.Application.Features.Sales.Commands;

using System.Collections.Generic;

using ERP.Domain.Sales.Orders;

using MediatR;

public sealed record CreateOrderCommand(
    int CustomerId,
    PaymentMethod PaymentMethod,
    string ShippingAddress,
    List<CreateOrderLineCommand> Lines
) : IRequest<int>;

public sealed record CreateOrderLineCommand(
    int ProductId,
    int Quantity,
    decimal UnitPrice = 0,
    decimal DiscountPercentage = 0
);
