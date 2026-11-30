namespace ERP.Application.Features.Reports.Queries;

using System;

using ERP.Application.Features.Reports.DTOs;
using ERP.Domain.Sales.Invoices;

using MediatR;

public sealed record GetDashboardSummaryQuery : IRequest<DashboardSummaryDto>;

public sealed record GetSalesReportQuery(
    DateTime? From = null,
    DateTime? To = null,
    string GroupBy = "month") : IRequest<SalesReportDto>;

public sealed record GetInventoryReportQuery(
    int? CategoryId = null,
    bool LowStockOnly = false) : IRequest<InventoryReportDto>;

public sealed record GetInvoicesReportQuery(
    DateTime? From = null,
    DateTime? To = null,
    InvoiceStatus? Status = null) : IRequest<InvoicesReportDto>;

public sealed record ExportReportCsvQuery(
    string ReportType,
    DateTime? From = null,
    DateTime? To = null,
    string GroupBy = "month",
    int? CategoryId = null,
    bool LowStockOnly = false,
    InvoiceStatus? Status = null) : IRequest<ReportCsvExportDto>;
