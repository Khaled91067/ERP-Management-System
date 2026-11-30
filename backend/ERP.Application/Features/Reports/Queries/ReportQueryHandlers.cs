namespace ERP.Application.Features.Reports.Queries;

using System;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Common;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Features.Reports.DTOs;
using ERP.Domain.Identity.Permissions;
using ERP.Domain.Identity.Roles;
using ERP.Domain.Shared.Exceptions;

using MediatR;

public sealed class GetDashboardSummaryQueryHandler(
    IReportsRepository reportsRepository,
    ICurrentUserService currentUserService)
    : IRequestHandler<GetDashboardSummaryQuery, DashboardSummaryDto>
{
    public async Task<DashboardSummaryDto> Handle(
        GetDashboardSummaryQuery request,
        CancellationToken cancellationToken)
    {
        var isAdmin = currentUserService.IsInRole(RoleConstants.Administrator);
        var perms = currentUserService.Permissions;
        var hasReportsRead = isAdmin || perms.Contains(Permissions.Reports.Read);

        var canSeeSales = hasReportsRead || perms.Contains(Permissions.Orders.Read);
        var canSeeInventory = hasReportsRead || perms.Contains(Permissions.Products.Read);
        var canSeeFinance = hasReportsRead || perms.Contains(Permissions.Invoices.Read);
        var canSeePurchasing = hasReportsRead || perms.Contains(Permissions.PurchaseOrders.Read);

        return await reportsRepository.GetDashboardSummaryAsync(
            canSeeSales,
            canSeeInventory,
            canSeeFinance,
            canSeePurchasing,
            cancellationToken);
    }
}

public sealed class GetSalesReportQueryHandler(IReportsRepository reportsRepository)
    : IRequestHandler<GetSalesReportQuery, SalesReportDto>
{
    public Task<SalesReportDto> Handle(GetSalesReportQuery request, CancellationToken cancellationToken)
    {
        var normalizedGroupBy = NormalizeGroupBy(request.GroupBy);
        return reportsRepository.GetSalesReportAsync(request.From, request.To, normalizedGroupBy, cancellationToken);
    }

    internal static string NormalizeGroupBy(string? groupBy) =>
        (groupBy ?? "month").Trim().ToLowerInvariant() switch
        {
            "day" => "day",
            "week" => "week",
            _ => "month"
        };
}

public sealed class GetInventoryReportQueryHandler(IReportsRepository reportsRepository)
    : IRequestHandler<GetInventoryReportQuery, InventoryReportDto>
{
    public Task<InventoryReportDto> Handle(GetInventoryReportQuery request, CancellationToken cancellationToken)
        => reportsRepository.GetInventoryReportAsync(request.CategoryId, request.LowStockOnly, cancellationToken);
}

public sealed class GetInvoicesReportQueryHandler(IReportsRepository reportsRepository)
    : IRequestHandler<GetInvoicesReportQuery, InvoicesReportDto>
{
    public Task<InvoicesReportDto> Handle(GetInvoicesReportQuery request, CancellationToken cancellationToken)
        => reportsRepository.GetInvoicesReportAsync(request.From, request.To, request.Status, cancellationToken);
}

public sealed class ExportReportCsvQueryHandler(IReportsRepository reportsRepository)
    : IRequestHandler<ExportReportCsvQuery, ReportCsvExportDto>
{
    public async Task<ReportCsvExportDto> Handle(ExportReportCsvQuery request, CancellationToken cancellationToken)
    {
        var reportType = (request.ReportType ?? string.Empty).Trim().ToLowerInvariant();
        var sb = new StringBuilder();

        switch (reportType)
        {
            case "sales":
            {
                var groupBy = GetSalesReportQueryHandler.NormalizeGroupBy(request.GroupBy);
                var report = await reportsRepository.GetSalesReportAsync(request.From, request.To, groupBy, cancellationToken);

                sb.AppendLine("Section,Period / Product,SKU,Order Count / Qty Sold,Revenue (EGP)");
                foreach (var point in report.Series)
                {
                    sb.AppendLine(CsvRow(
                        "TimeSeries",
                        point.PeriodLabel,
                        string.Empty,
                        point.OrderCount.ToString(CultureInfo.InvariantCulture),
                        point.Revenue.ToString("F2", CultureInfo.InvariantCulture)));
                }

                foreach (var product in report.TopProducts)
                {
                    sb.AppendLine(CsvRow(
                        "TopProduct",
                        product.ProductName,
                        product.Sku,
                        product.QuantitySold.ToString(CultureInfo.InvariantCulture),
                        product.Revenue.ToString("F2", CultureInfo.InvariantCulture)));
                }

                break;
            }

            case "inventory":
            {
                var report = await reportsRepository.GetInventoryReportAsync(
                    request.CategoryId,
                    request.LowStockOnly,
                    cancellationToken);

                sb.AppendLine("ID,SKU,Name,Category,Stock Quantity,Reorder Level,Cost Price (EGP),Unit Price (EGP),Total Cost Value (EGP),Potential Profit (EGP),Stock Status");
                foreach (var item in report.Items)
                {
                    sb.AppendLine(CsvRow(
                        item.Id.ToString(CultureInfo.InvariantCulture),
                        item.Sku,
                        item.Name,
                        item.CategoryName,
                        item.StockQuantity.ToString(CultureInfo.InvariantCulture),
                        item.ReorderLevel.ToString(CultureInfo.InvariantCulture),
                        item.CostPrice.ToString("F2", CultureInfo.InvariantCulture),
                        item.UnitPrice.ToString("F2", CultureInfo.InvariantCulture),
                        item.TotalCostValue.ToString("F2", CultureInfo.InvariantCulture),
                        item.PotentialProfit.ToString("F2", CultureInfo.InvariantCulture),
                        item.StockStatus));
                }

                break;
            }

            case "invoices":
            {
                var report = await reportsRepository.GetInvoicesReportAsync(
                    request.From,
                    request.To,
                    request.Status,
                    cancellationToken);

                sb.AppendLine("Section,Label,Count,Total Amount (EGP)");
                foreach (var statusRow in report.ByStatus)
                {
                    sb.AppendLine(CsvRow(
                        "ByStatus",
                        statusRow.Status,
                        statusRow.Count.ToString(CultureInfo.InvariantCulture),
                        statusRow.TotalAmount.ToString("F2", CultureInfo.InvariantCulture)));
                }

                foreach (var bucket in report.AgingBuckets)
                {
                    sb.AppendLine(CsvRow(
                        "AgingBucket",
                        bucket.Bucket,
                        bucket.Count.ToString(CultureInfo.InvariantCulture),
                        bucket.TotalAmount.ToString("F2", CultureInfo.InvariantCulture)));
                }

                break;
            }

            default:
                throw new BusinessRuleValidationException(
                    $"Unsupported report type '{request.ReportType}'. Supported types are: sales, inventory, invoices.");
        }

        var preamble = Encoding.UTF8.GetPreamble();
        var csvBytes = Encoding.UTF8.GetBytes(sb.ToString());
        var payload = new byte[preamble.Length + csvBytes.Length];
        Buffer.BlockCopy(preamble, 0, payload, 0, preamble.Length);
        Buffer.BlockCopy(csvBytes, 0, payload, preamble.Length, csvBytes.Length);

        var fileName = $"erp-{reportType}-report-{DateTime.UtcNow:yyyyMMdd}.csv";
        return new ReportCsvExportDto(payload, fileName, "text/csv; charset=utf-8");
    }

    private static string CsvRow(params string[] values)
        => string.Join(",", values.Select(EscapeCsv));

    public static string EscapeCsv(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        var sanitized = value;
        var trimmedStart = value.TrimStart(' ');
        if (trimmedStart.Length > 0 && trimmedStart[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            sanitized = $"'{value}";
        }
        else if (value[0] is '\t' or '\r')
        {
            sanitized = $"'{value}";
        }

        var needsQuotes = sanitized.Contains(',')
            || sanitized.Contains('"')
            || sanitized.Contains('\n')
            || sanitized.Contains('\r');
        return needsQuotes ? $"\"{sanitized.Replace("\"", "\"\"")}\"" : sanitized;
    }
}
