namespace ERP.Application.Abstractions.Repositories;

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using ERP.Domain.Sales.Invoices;

public interface IInvoiceRepository : IGenericRepository<Invoice>
{
    Task<Invoice?> GetByIdWithLinesAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<Invoice?> GetByIdWithLinesNoTrackingAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsNonCancelledForOrderAsync(
        int orderId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<OverdueInvoiceResult>> MarkOverdueSentInvoicesAsync(
        DateTime utcNow,
        CancellationToken cancellationToken = default);
}

public sealed record OverdueInvoiceResult(
    int Id,
    int CustomerId,
    decimal TotalAmount,
    DateTime DueDate);
