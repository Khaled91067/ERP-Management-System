namespace ERP.Application.Features.Reports.DTOs;

using System;
using System.Collections.Generic;

public sealed record DashboardSummaryDto(
    SalesMetricsDto? Sales,
    InventoryMetricsDto? Inventory,
    FinanceMetricsDto? Finance,
    PurchasingMetricsDto? Purchasing);

public sealed record SalesMetricsDto(
    decimal TotalRevenue,
    int TotalOrders,
    int PendingOrders,
    decimal RevenueThisMonth,
    decimal RevenueLastMonth,
    IReadOnlyList<DashboardRecentOrderDto> RecentOrders);

public sealed record DashboardRecentOrderDto(
    int Id,
    string CustomerName,
    DateTime OrderDate,
    string Status,
    decimal TotalAmount);

public sealed record InventoryMetricsDto(
    int TotalActiveProducts,
    int LowStockCount,
    int OutOfStockCount,
    decimal TotalInventoryCostValue,
    IReadOnlyList<LowStockProductSummaryDto> LowStockProducts);

public sealed record LowStockProductSummaryDto(
    int Id,
    string Name,
    string Sku,
    int StockQuantity,
    int ReorderLevel);

public sealed record FinanceMetricsDto(
    decimal OpenReceivables,
    int OverdueInvoicesCount,
    decimal OverdueInvoicesAmount,
    decimal CollectedRevenue);

public sealed record PurchasingMetricsDto(
    int AwaitingApprovalCount,
    int AwaitingReceiptCount);

public sealed record SalesReportDto(
    decimal TotalRevenue,
    int TotalOrders,
    decimal AverageOrderValue,
    string GroupBy,
    IReadOnlyList<SalesTimeSeriesItemDto> Series,
    IReadOnlyList<TopSellingProductDto> TopProducts);

public sealed record SalesTimeSeriesItemDto(
    string PeriodLabel,
    int OrderCount,
    decimal Revenue);

public sealed record TopSellingProductDto(
    int ProductId,
    string ProductName,
    string Sku,
    int QuantitySold,
    decimal Revenue);

public sealed record InventoryReportDto(
    int TotalSkus,
    int TotalUnitsInStock,
    decimal TotalCostValue,
    decimal TotalRetailValue,
    int LowStockCount,
    int OutOfStockCount,
    IReadOnlyList<InventoryReportItemDto> Items);

public sealed record InventoryReportItemDto(
    int Id,
    string Sku,
    string Name,
    string CategoryName,
    int StockQuantity,
    int ReorderLevel,
    decimal CostPrice,
    decimal UnitPrice,
    decimal TotalCostValue,
    decimal PotentialProfit,
    string StockStatus);

public sealed record InvoicesReportDto(
    int TotalInvoiceCount,
    decimal TotalInvoicedAmount,
    decimal TotalPaidAmount,
    decimal TotalUnpaidAmount,
    IReadOnlyList<InvoiceStatusSummaryDto> ByStatus,
    IReadOnlyList<AgingBucketDto> AgingBuckets);

public sealed record InvoiceStatusSummaryDto(
    string Status,
    int Count,
    decimal TotalAmount);

public sealed record AgingBucketDto(
    string Bucket,
    int Count,
    decimal TotalAmount);

public sealed record ReportCsvExportDto(
    byte[] Content,
    string FileName,
    string ContentType);
