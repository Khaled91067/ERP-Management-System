namespace ERP.Application.Features.Finance.Commands;

public sealed record UpdateInvoiceCommand(
    int Id,
    DateTime DueDate,
    string? RowVersion = null) : IRequest<bool>;
