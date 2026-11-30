namespace ERP.Infrastructure.Repositories;

using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Repositories;
using ERP.Application.Features.Reports.DTOs;
using ERP.Domain.Catalog.Products;
using ERP.Domain.Purchasing.PurchaseOrders;
using ERP.Domain.Sales.Invoices;
using ERP.Domain.Sales.Orders;
using ERP.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

public sealed class ReportsRepository(AppDbContext context) : IReportsRepository
{
    private static readonly DateTime WeekEpochMonday = new(2000, 1, 3, 0, 0, 0, DateTimeKind.Utc);

    public async Task<DashboardSummaryDto> GetDashboardSummaryAsync(
        bool includeSales,
        bool includeInventory,
        bool includeFinance,
        bool includePurchasing,
        CancellationToken cancellationToken = default)
    {
        if (!includeSales && !includeInventory && !includeFinance && !includePurchasing)
        {
            return new DashboardSummaryDto(null, null, null, null);
        }

        if (!context.Database.IsSqlServer())
        {
            var salesFallback = includeSales ? await GetSalesMetricsAsync(cancellationToken) : null;
            var inventoryFallback = includeInventory ? await GetInventoryMetricsAsync(cancellationToken) : null;
            var financeFallback = includeFinance ? await GetFinanceMetricsAsync(cancellationToken) : null;
            var purchasingFallback = includePurchasing ? await GetPurchasingMetricsAsync(cancellationToken) : null;
            return new DashboardSummaryDto(salesFallback, inventoryFallback, financeFallback, purchasingFallback);
        }

        var now = DateTime.UtcNow;
        var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var prevMonthStart = monthStart.AddMonths(-1);

        var connection = context.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;
        if (shouldClose)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "dbo.usp_GetDashboardSummary";
            command.CommandType = CommandType.StoredProcedure;
            command.Transaction = context.Database.CurrentTransaction?.GetDbTransaction();

            AddParameter(command, "@IncludeSales", includeSales);
            AddParameter(command, "@IncludeInventory", includeInventory);
            AddParameter(command, "@IncludeFinance", includeFinance);
            AddParameter(command, "@IncludePurchasing", includePurchasing);
            AddParameter(command, "@MonthStart", monthStart);
            AddParameter(command, "@PrevMonthStart", prevMonthStart);

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);

            SalesMetricsDto? sales = null;
            InventoryMetricsDto? inventory = null;
            FinanceMetricsDto? finance = null;
            PurchasingMetricsDto? purchasing = null;
            var hasActiveResultSet = true;

            if (includeSales)
            {
                decimal totalRevenue = 0m, revenueThisMonth = 0m, revenueLastMonth = 0m;
                int totalOrders = 0, pendingOrders = 0;

                if (await reader.ReadAsync(cancellationToken))
                {
                    totalRevenue = reader.GetDecimal(0);
                    totalOrders = reader.GetInt32(1);
                    pendingOrders = reader.GetInt32(2);
                    revenueThisMonth = reader.GetDecimal(3);
                    revenueLastMonth = reader.GetDecimal(4);
                }

                var recentOrders = new List<DashboardRecentOrderDto>();
                if (await reader.NextResultAsync(cancellationToken))
                {
                    while (await reader.ReadAsync(cancellationToken))
                    {
                        var statusEnum = (OrderStatus)reader.GetInt32(3);
                        recentOrders.Add(new DashboardRecentOrderDto(
                            reader.GetInt32(0),
                            reader.GetString(1),
                            reader.GetDateTime(2),
                            statusEnum.ToString(),
                            reader.GetDecimal(4)));
                    }
                }

                sales = new SalesMetricsDto(
                    totalRevenue,
                    totalOrders,
                    pendingOrders,
                    revenueThisMonth,
                    revenueLastMonth,
                    recentOrders);

                hasActiveResultSet = await reader.NextResultAsync(cancellationToken);
            }

            if (includeInventory && hasActiveResultSet)
            {
                int totalActive = 0, lowStock = 0, outOfStock = 0;
                decimal costValuation = 0m;

                if (await reader.ReadAsync(cancellationToken))
                {
                    totalActive = reader.GetInt32(0);
                    lowStock = reader.GetInt32(1);
                    outOfStock = reader.GetInt32(2);
                    costValuation = reader.GetDecimal(3);
                }

                var lowStockProducts = new List<LowStockProductSummaryDto>();
                if (await reader.NextResultAsync(cancellationToken))
                {
                    while (await reader.ReadAsync(cancellationToken))
                    {
                        lowStockProducts.Add(new LowStockProductSummaryDto(
                            reader.GetInt32(0),
                            reader.GetString(1),
                            reader.GetString(2),
                            reader.GetInt32(3),
                            reader.GetInt32(4)));
                    }
                }

                inventory = new InventoryMetricsDto(
                    totalActive,
                    lowStock,
                    outOfStock,
                    costValuation,
                    lowStockProducts);

                hasActiveResultSet = await reader.NextResultAsync(cancellationToken);
            }

            if (includeFinance && hasActiveResultSet)
            {
                decimal openReceivables = 0m, overdueAmount = 0m, collected = 0m;
                int overdueCount = 0;

                if (await reader.ReadAsync(cancellationToken))
                {
                    openReceivables = reader.GetDecimal(0);
                    overdueCount = reader.GetInt32(1);
                    overdueAmount = reader.GetDecimal(2);
                    collected = reader.GetDecimal(3);
                }

                finance = new FinanceMetricsDto(
                    openReceivables,
                    overdueCount,
                    overdueAmount,
                    collected);

                hasActiveResultSet = await reader.NextResultAsync(cancellationToken);
            }

            if (includePurchasing && hasActiveResultSet)
            {
                int awaitingApproval = 0, awaitingReceipt = 0;

                if (await reader.ReadAsync(cancellationToken))
                {
                    awaitingApproval = reader.GetInt32(0);
                    awaitingReceipt = reader.GetInt32(1);
                }

                purchasing = new PurchasingMetricsDto(awaitingApproval, awaitingReceipt);
            }

            return new DashboardSummaryDto(sales, inventory, finance, purchasing);
        }
        finally
        {
            if (shouldClose)
            {
                await connection.CloseAsync();
            }
        }
    }

    private static void AddParameter(DbCommand command, string name, object? value)
    {
        var param = command.CreateParameter();
        param.ParameterName = name;
        param.Value = value ?? DBNull.Value;
        command.Parameters.Add(param);
    }

    private async Task<SalesMetricsDto> GetSalesMetricsAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var thisMonthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var lastMonthStart = thisMonthStart.AddMonths(-1);

        var activeOrders = context.Orders
            .AsNoTracking()
            .Where(o => o.Status != OrderStatus.Cancelled);

        var totalOrders = await activeOrders.CountAsync(cancellationToken);

        var totalRevenue = await activeOrders
            .SumAsync(o => (decimal?)((decimal)(object)o.TotalAmount), cancellationToken) ?? 0m;

        var pendingOrders = await activeOrders
            .CountAsync(o => o.Status == OrderStatus.Pending, cancellationToken);

        var revenueThisMonth = await activeOrders
            .Where(o => o.OrderDate >= thisMonthStart)
            .SumAsync(o => (decimal?)((decimal)(object)o.TotalAmount), cancellationToken) ?? 0m;

        var revenueLastMonth = await activeOrders
            .Where(o => o.OrderDate >= lastMonthStart && o.OrderDate < thisMonthStart)
            .SumAsync(o => (decimal?)((decimal)(object)o.TotalAmount), cancellationToken) ?? 0m;

        var recentOrders = await context.Orders
            .AsNoTracking()
            .OrderByDescending(o => o.OrderDate)
            .ThenByDescending(o => o.Id)
            .Take(5)
            .Select(o => new DashboardRecentOrderDto(
                o.Id,
                o.Customer != null ? o.Customer.Name : string.Empty,
                o.OrderDate,
                o.Status.ToString(),
                (decimal)(object)o.TotalAmount))
            .ToListAsync(cancellationToken);

        return new SalesMetricsDto(
            totalRevenue,
            totalOrders,
            pendingOrders,
            revenueThisMonth,
            revenueLastMonth,
            recentOrders);
    }

    private async Task<InventoryMetricsDto> GetInventoryMetricsAsync(CancellationToken cancellationToken = default)
    {
        var products = context.Products.AsNoTracking();

        var totalActiveProducts = await products.CountAsync(cancellationToken);

        var lowStockCount = await products
            .CountAsync(p => p.ReorderLevel > 0 && p.StockQuantity <= p.ReorderLevel, cancellationToken);

        var outOfStockCount = await products
            .CountAsync(p => p.StockQuantity == 0, cancellationToken);

        var totalInventoryCostValue = await products
            .SumAsync(
                p => (decimal?)(p.StockQuantity * (decimal)(object)p.CostPrice),
                cancellationToken) ?? 0m;

        var lowStockProducts = await products
            .Where(p => p.ReorderLevel > 0 && p.StockQuantity <= p.ReorderLevel)
            .OrderBy(p => p.StockQuantity)
            .ThenBy(p => p.Name)
            .Take(5)
            .Select(p => new LowStockProductSummaryDto(
                p.Id,
                p.Name,
                p.Sku,
                p.StockQuantity,
                p.ReorderLevel))
            .ToListAsync(cancellationToken);

        return new InventoryMetricsDto(
            totalActiveProducts,
            lowStockCount,
            outOfStockCount,
            totalInventoryCostValue,
            lowStockProducts);
    }

    private async Task<FinanceMetricsDto> GetFinanceMetricsAsync(CancellationToken cancellationToken = default)
    {
        var invoices = context.Invoices.AsNoTracking();

        var openReceivables = await invoices
            .Where(i => i.Status == InvoiceStatus.Sent || i.Status == InvoiceStatus.Overdue)
            .SumAsync(i => (decimal?)((decimal)(object)i.TotalAmount), cancellationToken) ?? 0m;

        var overdueInvoicesCount = await invoices
            .CountAsync(i => i.Status == InvoiceStatus.Overdue, cancellationToken);

        var overdueInvoicesAmount = await invoices
            .Where(i => i.Status == InvoiceStatus.Overdue)
            .SumAsync(i => (decimal?)((decimal)(object)i.TotalAmount), cancellationToken) ?? 0m;

        var collectedRevenue = await invoices
            .Where(i => i.Status == InvoiceStatus.Paid)
            .SumAsync(i => (decimal?)((decimal)(object)i.TotalAmount), cancellationToken) ?? 0m;

        return new FinanceMetricsDto(
            openReceivables,
            overdueInvoicesCount,
            overdueInvoicesAmount,
            collectedRevenue);
    }

    private async Task<PurchasingMetricsDto> GetPurchasingMetricsAsync(CancellationToken cancellationToken = default)
    {
        var purchaseOrders = context.PurchaseOrders.AsNoTracking();

        var awaitingApprovalCount = await purchaseOrders
            .CountAsync(
                po => po.Status == PurchaseOrderStatus.Draft || po.Status == PurchaseOrderStatus.Submitted,
                cancellationToken);

        var awaitingReceiptCount = await purchaseOrders
            .CountAsync(po => po.Status == PurchaseOrderStatus.Approved, cancellationToken);

        return new PurchasingMetricsDto(awaitingApprovalCount, awaitingReceiptCount);
    }

    public async Task<SalesReportDto> GetSalesReportAsync(
        DateTime? from,
        DateTime? to,
        string groupBy,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Order> ordersQuery = context.Orders
            .AsNoTracking()
            .Where(o => o.Status != OrderStatus.Cancelled);

        if (from.HasValue)
        {
            ordersQuery = ordersQuery.Where(o => o.OrderDate >= from.Value);
        }

        if (to.HasValue)
        {
            ordersQuery = ordersQuery.Where(o => o.OrderDate <= to.Value);
        }

        var totalOrders = await ordersQuery.CountAsync(cancellationToken);
        var totalRevenue = await ordersQuery
            .SumAsync(o => (decimal?)((decimal)(object)o.TotalAmount), cancellationToken) ?? 0m;
        var averageOrderValue = totalOrders > 0 ? Math.Round(totalRevenue / totalOrders, 2) : 0m;

        List<SalesTimeSeriesItemDto> series;

        var projectedOrders = ordersQuery.Select(o => new
        {
            o.OrderDate,
            Amount = (decimal)(object)o.TotalAmount
        });

        switch (groupBy)
        {
            case "day":
            {
                var grouped = await projectedOrders
                    .GroupBy(o => new { o.OrderDate.Year, o.OrderDate.Month, o.OrderDate.Day })
                    .Select(g => new
                    {
                        g.Key.Year,
                        g.Key.Month,
                        g.Key.Day,
                        OrderCount = g.Count(),
                        Revenue = g.Sum(o => o.Amount)
                    })
                    .OrderBy(x => x.Year)
                    .ThenBy(x => x.Month)
                    .ThenBy(x => x.Day)
                    .ToListAsync(cancellationToken);

                series = grouped
                    .Select(x => new SalesTimeSeriesItemDto(
                        $"{x.Year:D4}-{x.Month:D2}-{x.Day:D2}",
                        x.OrderCount,
                        x.Revenue))
                    .ToList();
                break;
            }

            case "week":
            {
                var grouped = await projectedOrders
                    .GroupBy(o => EF.Functions.DateDiffDay(WeekEpochMonday, o.OrderDate) / 7)
                    .Select(g => new
                    {
                        WeekIndex = g.Key,
                        OrderCount = g.Count(),
                        Revenue = g.Sum(o => o.Amount)
                    })
                    .OrderBy(x => x.WeekIndex)
                    .ToListAsync(cancellationToken);

                series = grouped
                    .Select(x =>
                    {
                        var weekStart = WeekEpochMonday.AddDays(x.WeekIndex * 7);
                        return new SalesTimeSeriesItemDto(
                            weekStart.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                            x.OrderCount,
                            x.Revenue);
                    })
                    .ToList();
                break;
            }

            default:
            {
                var grouped = await projectedOrders
                    .GroupBy(o => new { o.OrderDate.Year, o.OrderDate.Month })
                    .Select(g => new
                    {
                        g.Key.Year,
                        g.Key.Month,
                        OrderCount = g.Count(),
                        Revenue = g.Sum(o => o.Amount)
                    })
                    .OrderBy(x => x.Year)
                    .ThenBy(x => x.Month)
                    .ToListAsync(cancellationToken);

                series = grouped
                    .Select(x => new SalesTimeSeriesItemDto(
                        $"{x.Year:D4}-{x.Month:D2}",
                        x.OrderCount,
                        x.Revenue))
                    .ToList();
                break;
            }
        }

        IQueryable<OrderLine> linesQuery = context.OrderLines
            .AsNoTracking()
            .Where(ol => ol.Order != null && ol.Order.Status != OrderStatus.Cancelled);

        if (from.HasValue)
        {
            linesQuery = linesQuery.Where(ol => ol.Order!.OrderDate >= from.Value);
        }

        if (to.HasValue)
        {
            linesQuery = linesQuery.Where(ol => ol.Order!.OrderDate <= to.Value);
        }

        var topProductsRaw = await linesQuery
            .Select(ol => new
            {
                ol.ProductId,
                ProductName = ol.Product != null ? ol.Product.Name : string.Empty,
                Sku = ol.Product != null ? ol.Product.Sku : string.Empty,
                ol.Quantity,
                LineRevenue = (double)ol.Quantity * (double)(decimal)(object)ol.UnitPrice * (100.0 - (double)ol.DiscountPercentage) / 100.0
            })
            .GroupBy(x => new { x.ProductId, x.ProductName, x.Sku })
            .Select(g => new
            {
                g.Key.ProductId,
                g.Key.ProductName,
                g.Key.Sku,
                QuantitySold = g.Sum(x => x.Quantity),
                Revenue = g.Sum(x => x.LineRevenue)
            })
            .OrderByDescending(p => p.Revenue)
            .ThenByDescending(p => p.QuantitySold)
            .Take(10)
            .ToListAsync(cancellationToken);

        var topProducts = topProductsRaw
            .Select(p => new TopSellingProductDto(
                p.ProductId,
                p.ProductName,
                p.Sku,
                p.QuantitySold,
                Math.Round((decimal)p.Revenue, 2)))
            .ToList();

        return new SalesReportDto(
            totalRevenue,
            totalOrders,
            averageOrderValue,
            groupBy,
            series,
            topProducts);
    }

    public async Task<InventoryReportDto> GetInventoryReportAsync(
        int? categoryId,
        bool lowStockOnly,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Product> query = context.Products.AsNoTracking();

        if (categoryId.HasValue)
        {
            query = query.Where(p => p.CategoryId == categoryId.Value);
        }

        if (lowStockOnly)
        {
            query = query.Where(p => p.StockQuantity == 0 || (p.ReorderLevel > 0 && p.StockQuantity <= p.ReorderLevel));
        }

        var summary = await query
            .Select(p => new
            {
                p.StockQuantity,
                p.ReorderLevel,
                CostValue = p.StockQuantity * (decimal)(object)p.CostPrice,
                RetailValue = p.StockQuantity * (decimal)(object)p.UnitPrice
            })
            .GroupBy(_ => 1)
            .Select(g => new
            {
                TotalSkus = g.Count(),
                TotalUnitsInStock = g.Sum(p => p.StockQuantity),
                TotalCostValue = g.Sum(p => p.CostValue),
                TotalRetailValue = g.Sum(p => p.RetailValue),
                LowStockCount = g.Count(p => p.ReorderLevel > 0 && p.StockQuantity <= p.ReorderLevel),
                OutOfStockCount = g.Count(p => p.StockQuantity == 0)
            })
            .FirstOrDefaultAsync(cancellationToken);

        var items = await query
            .OrderBy(p => p.StockQuantity)
            .ThenBy(p => p.Name)
            .Select(p => new InventoryReportItemDto(
                p.Id,
                p.Sku,
                p.Name,
                p.Category != null ? p.Category.Name : string.Empty,
                p.StockQuantity,
                p.ReorderLevel,
                (decimal)(object)p.CostPrice,
                (decimal)(object)p.UnitPrice,
                p.StockQuantity * (decimal)(object)p.CostPrice,
                p.StockQuantity * ((decimal)(object)p.UnitPrice - (decimal)(object)p.CostPrice),
                p.StockQuantity == 0
                    ? "OutOfStock"
                    : (p.ReorderLevel > 0 && p.StockQuantity <= p.ReorderLevel ? "LowStock" : "Healthy")))
            .ToListAsync(cancellationToken);

        return new InventoryReportDto(
            summary?.TotalSkus ?? 0,
            summary?.TotalUnitsInStock ?? 0,
            summary?.TotalCostValue ?? 0m,
            summary?.TotalRetailValue ?? 0m,
            summary?.LowStockCount ?? 0,
            summary?.OutOfStockCount ?? 0,
            items);
    }

    public async Task<InvoicesReportDto> GetInvoicesReportAsync(
        DateTime? from,
        DateTime? to,
        InvoiceStatus? status,
        CancellationToken cancellationToken = default)
    {
        if (context.Database.IsSqlServer())
        {
            return await GetInvoicesReportStoredProcAsync(from, to, status, cancellationToken);
        }

        IQueryable<Invoice> query = context.Invoices.AsNoTracking();

        if (from.HasValue)
        {
            query = query.Where(i => i.InvoiceDate >= from.Value);
        }

        if (to.HasValue)
        {
            query = query.Where(i => i.InvoiceDate <= to.Value);
        }

        if (status.HasValue)
        {
            query = query.Where(i => i.Status == status.Value);
        }

        var statusAggregates = await query
            .Select(i => new
            {
                i.Status,
                Amount = (decimal)(object)i.TotalAmount
            })
            .GroupBy(i => i.Status)
            .Select(g => new
            {
                Status = g.Key,
                Count = g.Count(),
                TotalAmount = g.Sum(i => i.Amount)
            })
            .ToListAsync(cancellationToken);

        var statusLookup = statusAggregates.ToDictionary(x => x.Status);
        var orderedStatuses = new[]
        {
            InvoiceStatus.Draft,
            InvoiceStatus.Sent,
            InvoiceStatus.Paid,
            InvoiceStatus.Overdue,
            InvoiceStatus.Cancelled
        };

        var byStatus = orderedStatuses
            .Select(s => statusLookup.TryGetValue(s, out var agg)
                ? new InvoiceStatusSummaryDto(s.ToString(), agg.Count, agg.TotalAmount)
                : new InvoiceStatusSummaryDto(s.ToString(), 0, 0m))
            .ToList();

        var totalInvoiceCount = statusAggregates.Sum(x => x.Count);
        var totalInvoicedAmount = statusAggregates
            .Where(x => x.Status != InvoiceStatus.Cancelled)
            .Sum(x => x.TotalAmount);
        var totalPaidAmount = statusLookup.TryGetValue(InvoiceStatus.Paid, out var paid) ? paid.TotalAmount : 0m;
        var totalUnpaidAmount =
            (statusLookup.TryGetValue(InvoiceStatus.Sent, out var sent) ? sent.TotalAmount : 0m) +
            (statusLookup.TryGetValue(InvoiceStatus.Overdue, out var overdue) ? overdue.TotalAmount : 0m);

        var today = DateTime.UtcNow.Date;
        var unpaidQuery = query.Where(i => i.Status == InvoiceStatus.Sent || i.Status == InvoiceStatus.Overdue);

        var agingAggregates = await unpaidQuery
            .Select(i => new
            {
                BucketKey =
                    EF.Functions.DateDiffDay(i.DueDate, today) <= 0 ? 0 :
                    EF.Functions.DateDiffDay(i.DueDate, today) <= 30 ? 1 :
                    EF.Functions.DateDiffDay(i.DueDate, today) <= 60 ? 2 : 3,
                Amount = (decimal)(object)i.TotalAmount
            })
            .GroupBy(x => x.BucketKey)
            .Select(g => new
            {
                BucketKey = g.Key,
                Count = g.Count(),
                TotalAmount = g.Sum(x => x.Amount)
            })
            .ToListAsync(cancellationToken);

        var agingLookup = agingAggregates.ToDictionary(x => x.BucketKey);
        var bucketLabels = new (int Key, string Label)[]
        {
            (0, "Current"),
            (1, "1-30 Days Overdue"),
            (2, "31-60 Days Overdue"),
            (3, "60+ Days Overdue")
        };

        var agingBuckets = bucketLabels
            .Select(b => agingLookup.TryGetValue(b.Key, out var agg)
                ? new AgingBucketDto(b.Label, agg.Count, agg.TotalAmount)
                : new AgingBucketDto(b.Label, 0, 0m))
            .ToList();

        return new InvoicesReportDto(
            totalInvoiceCount,
            totalInvoicedAmount,
            totalPaidAmount,
            totalUnpaidAmount,
            byStatus,
            agingBuckets);
    }

    private async Task<InvoicesReportDto> GetInvoicesReportStoredProcAsync(
        DateTime? from,
        DateTime? to,
        InvoiceStatus? status,
        CancellationToken cancellationToken)
    {
        var connection = context.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;
        if (shouldClose)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "dbo.usp_GetInvoicesArAging";
            command.CommandType = CommandType.StoredProcedure;
            command.Transaction = context.Database.CurrentTransaction?.GetDbTransaction();

            AddParameter(command, "@From", from);
            AddParameter(command, "@To", to);
            AddParameter(command, "@Status", status?.ToString());

            var statusLookup = new Dictionary<string, (int Count, decimal TotalAmount)>(StringComparer.OrdinalIgnoreCase);
            var agingLookup = new Dictionary<int, (int Count, decimal TotalAmount)>();

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);

            // Result set 1: Status breakdown
            while (await reader.ReadAsync(cancellationToken))
            {
                var statusName = reader.GetString(0);
                statusLookup[statusName] = (reader.GetInt32(1), reader.GetDecimal(2));
            }

            // Result set 2: AR Aging buckets
            if (await reader.NextResultAsync(cancellationToken))
            {
                while (await reader.ReadAsync(cancellationToken))
                {
                    var bucketKey = reader.GetInt32(0);
                    agingLookup[bucketKey] = (reader.GetInt32(1), reader.GetDecimal(2));
                }
            }

            var orderedStatuses = new[]
            {
                InvoiceStatus.Draft.ToString(),
                InvoiceStatus.Sent.ToString(),
                InvoiceStatus.Paid.ToString(),
                InvoiceStatus.Overdue.ToString(),
                InvoiceStatus.Cancelled.ToString()
            };

            var byStatus = orderedStatuses
                .Select(s => statusLookup.TryGetValue(s, out var agg)
                    ? new InvoiceStatusSummaryDto(s, agg.Count, agg.TotalAmount)
                    : new InvoiceStatusSummaryDto(s, 0, 0m))
                .ToList();

            var totalInvoiceCount = statusLookup.Values.Sum(x => x.Count);
            var totalInvoicedAmount = statusLookup
                .Where(kv => !kv.Key.Equals(InvoiceStatus.Cancelled.ToString(), StringComparison.OrdinalIgnoreCase))
                .Sum(kv => kv.Value.TotalAmount);
            var totalPaidAmount = statusLookup.TryGetValue(InvoiceStatus.Paid.ToString(), out var paid) ? paid.TotalAmount : 0m;
            var totalUnpaidAmount =
                (statusLookup.TryGetValue(InvoiceStatus.Sent.ToString(), out var sent) ? sent.TotalAmount : 0m) +
                (statusLookup.TryGetValue(InvoiceStatus.Overdue.ToString(), out var overdue) ? overdue.TotalAmount : 0m);

            var bucketLabels = new (int Key, string Label)[]
            {
                (0, "Current"),
                (1, "1-30 Days Overdue"),
                (2, "31-60 Days Overdue"),
                (3, "60+ Days Overdue")
            };

            var agingBuckets = bucketLabels
                .Select(b => agingLookup.TryGetValue(b.Key, out var agg)
                    ? new AgingBucketDto(b.Label, agg.Count, agg.TotalAmount)
                    : new AgingBucketDto(b.Label, 0, 0m))
                .ToList();

            return new InvoicesReportDto(
                totalInvoiceCount,
                totalInvoicedAmount,
                totalPaidAmount,
                totalUnpaidAmount,
                byStatus,
                agingBuckets);
        }
        finally
        {
            if (shouldClose)
            {
                await connection.CloseAsync();
            }
        }
    }
}
