using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ERP.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddReportingAndMaintenanceStoredProcedures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE OR ALTER PROCEDURE dbo.usp_GetDashboardSummary
                    @IncludeSales bit,
                    @IncludeInventory bit,
                    @IncludeFinance bit,
                    @IncludePurchasing bit,
                    @MonthStart datetime2,
                    @PrevMonthStart datetime2
                AS
                BEGIN
                    SET NOCOUNT ON;

                    IF @IncludeSales = 1
                    BEGIN
                        -- Result set: Sales KPIs (OrderStatus: Pending = 0, Cancelled = 4)
                        SELECT
                            CAST(ISNULL(SUM(TotalAmount), 0) AS decimal(18, 2)) AS TotalRevenue,
                            COUNT(*) AS TotalOrders,
                            ISNULL(SUM(CASE WHEN Status = 0 THEN 1 ELSE 0 END), 0) AS PendingOrders,
                            CAST(ISNULL(SUM(CASE WHEN OrderDate >= @MonthStart THEN TotalAmount ELSE 0 END), 0) AS decimal(18, 2)) AS RevenueThisMonth,
                            CAST(ISNULL(SUM(CASE WHEN OrderDate >= @PrevMonthStart AND OrderDate < @MonthStart THEN TotalAmount ELSE 0 END), 0) AS decimal(18, 2)) AS RevenueLastMonth
                        FROM dbo.Orders
                        WHERE IsDeleted = 0 AND Status <> 4;

                        -- Result set: Top 5 Recent Orders
                        SELECT TOP (5)
                            o.Id,
                            ISNULL(c.Name, N'') AS CustomerName,
                            o.OrderDate,
                            o.Status,
                            o.TotalAmount
                        FROM dbo.Orders o
                        LEFT JOIN dbo.Customers c ON c.Id = o.CustomerId
                        WHERE o.IsDeleted = 0
                        ORDER BY o.OrderDate DESC, o.Id DESC;
                    END;

                    IF @IncludeInventory = 1
                    BEGIN
                        -- Result set: Inventory KPIs
                        SELECT
                            COUNT(*) AS TotalActiveProducts,
                            ISNULL(SUM(CASE WHEN ReorderLevel > 0 AND StockQuantity <= ReorderLevel THEN 1 ELSE 0 END), 0) AS LowStockCount,
                            ISNULL(SUM(CASE WHEN StockQuantity = 0 THEN 1 ELSE 0 END), 0) AS OutOfStockCount,
                            CAST(ISNULL(SUM(CAST(StockQuantity AS decimal(18, 2)) * CostPrice), 0) AS decimal(18, 2)) AS TotalInventoryCostValue
                        FROM dbo.Products
                        WHERE IsDeleted = 0;

                        -- Result set: Top 5 Critical Low-Stock Products
                        SELECT TOP (5)
                            Id,
                            Name,
                            Sku,
                            StockQuantity,
                            ReorderLevel
                        FROM dbo.Products
                        WHERE IsDeleted = 0
                          AND ReorderLevel > 0
                          AND StockQuantity <= ReorderLevel
                        ORDER BY StockQuantity ASC, Name ASC;
                    END;

                    IF @IncludeFinance = 1
                    BEGIN
                        -- Result set: Finance KPIs
                        SELECT
                            CAST(ISNULL(SUM(CASE WHEN Status IN (N'Sent', N'Overdue') THEN TotalAmount ELSE 0 END), 0) AS decimal(18, 2)) AS OpenReceivables,
                            ISNULL(SUM(CASE WHEN Status = N'Overdue' THEN 1 ELSE 0 END), 0) AS OverdueInvoicesCount,
                            CAST(ISNULL(SUM(CASE WHEN Status = N'Overdue' THEN TotalAmount ELSE 0 END), 0) AS decimal(18, 2)) AS OverdueInvoicesAmount,
                            CAST(ISNULL(SUM(CASE WHEN Status = N'Paid' THEN TotalAmount ELSE 0 END), 0) AS decimal(18, 2)) AS CollectedRevenue
                        FROM dbo.Invoices
                        WHERE IsDeleted = 0;
                    END;

                    IF @IncludePurchasing = 1
                    BEGIN
                        -- Result set: Purchasing KPIs
                        SELECT
                            ISNULL(SUM(CASE WHEN Status IN (N'Draft', N'Submitted') THEN 1 ELSE 0 END), 0) AS AwaitingApprovalCount,
                            ISNULL(SUM(CASE WHEN Status = N'Approved' THEN 1 ELSE 0 END), 0) AS AwaitingReceiptCount
                        FROM dbo.PurchaseOrders
                        WHERE IsDeleted = 0;
                    END;
                END;
                """);

            migrationBuilder.Sql("""
                CREATE OR ALTER PROCEDURE dbo.usp_GetInvoicesArAging
                    @From datetime2 = NULL,
                    @To datetime2 = NULL,
                    @Status nvarchar(50) = NULL
                AS
                BEGIN
                    SET NOCOUNT ON;

                    -- Result set 1: Totals grouped by InvoiceStatus
                    WITH FilteredInvoices AS (
                        SELECT
                            Status,
                            DueDate,
                            TotalAmount
                        FROM dbo.Invoices
                        WHERE IsDeleted = 0
                          AND (@From IS NULL OR InvoiceDate >= @From)
                          AND (@To IS NULL OR InvoiceDate <= @To)
                          AND (@Status IS NULL OR Status = @Status)
                    )
                    SELECT
                        Status,
                        COUNT(*) AS InvoiceCount,
                        CAST(ISNULL(SUM(TotalAmount), 0) AS decimal(18, 2)) AS TotalAmount
                    FROM FilteredInvoices
                    GROUP BY Status;

                    -- Result set 2: AR Aging buckets for unpaid (Sent / Overdue) invoices
                    WITH FilteredUnpaid AS (
                        SELECT
                            TotalAmount,
                            DATEDIFF(DAY, CAST(DueDate AS date), CAST(SYSUTCDATETIME() AS date)) AS DaysPastDue
                        FROM dbo.Invoices
                        WHERE IsDeleted = 0
                          AND Status IN (N'Sent', N'Overdue')
                          AND (@From IS NULL OR InvoiceDate >= @From)
                          AND (@To IS NULL OR InvoiceDate <= @To)
                          AND (@Status IS NULL OR Status = @Status)
                    ),
                    Bucketed AS (
                        SELECT
                            CASE
                                WHEN DaysPastDue <= 0 THEN 0
                                WHEN DaysPastDue <= 30 THEN 1
                                WHEN DaysPastDue <= 60 THEN 2
                                ELSE 3
                            END AS BucketKey,
                            TotalAmount
                        FROM FilteredUnpaid
                    )
                    SELECT
                        BucketKey,
                        COUNT(*) AS InvoiceCount,
                        CAST(ISNULL(SUM(TotalAmount), 0) AS decimal(18, 2)) AS TotalAmount
                    FROM Bucketed
                    GROUP BY BucketKey;
                END;
                """);

            migrationBuilder.Sql("""
                CREATE OR ALTER PROCEDURE dbo.usp_MarkOverdueInvoices
                    @NowUtc datetime2
                AS
                BEGIN
                    SET NOCOUNT ON;

                    DECLARE @TodayUtc date = CAST(@NowUtc AS date);

                    UPDATE dbo.Invoices
                    SET
                        Status = N'Overdue',
                        LastModifiedAt = SYSDATETIMEOFFSET(),
                        LastModifiedBy = N'System'
                    OUTPUT
                        inserted.Id,
                        inserted.CustomerId,
                        inserted.TotalAmount,
                        inserted.DueDate
                    WHERE
                        IsDeleted = 0
                        AND Status = N'Sent'
                        AND CAST(DueDate AS date) < @TodayUtc;
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP PROCEDURE IF EXISTS dbo.usp_MarkOverdueInvoices;");
            migrationBuilder.Sql("DROP PROCEDURE IF EXISTS dbo.usp_GetInvoicesArAging;");
            migrationBuilder.Sql("DROP PROCEDURE IF EXISTS dbo.usp_GetDashboardSummary;");
        }
    }
}
