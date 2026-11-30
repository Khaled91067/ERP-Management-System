namespace ERP.Application.Abstractions.Repositories;

using System;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Features.Reports.DTOs;
using ERP.Domain.Sales.Invoices;

public interface IReportsRepository
{
    Task<DashboardSummaryDto> GetDashboardSummaryAsync(
        bool includeSales,
        bool includeInventory,
        bool includeFinance,
        bool includePurchasing,
        CancellationToken cancellationToken = default);

    Task<SalesReportDto> GetSalesReportAsync(
        DateTime? from,
        DateTime? to,
        string groupBy,
        CancellationToken cancellationToken = default);

    Task<InventoryReportDto> GetInventoryReportAsync(
        int? categoryId,
        bool lowStockOnly,
        CancellationToken cancellationToken = default);

    Task<InvoicesReportDto> GetInvoicesReportAsync(
        DateTime? from,
        DateTime? to,
        InvoiceStatus? status,
        CancellationToken cancellationToken = default);
}
