using System.Text;

using ERP.Application.Common.Models;
using ERP.Application.Features.Reports.DTOs;
using ERP.Domain.Notifications;
using ERP.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace ERP.Api.Tests;

public sealed class ReportsAndAnalyticsTests : IClassFixture<IntegrationTestWebApplicationFactory>
{
    private readonly IntegrationTestWebApplicationFactory _factory;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public ReportsAndAnalyticsTests(IntegrationTestWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task AuditTrailBuilder_IgnoresNotificationEntities()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var uniqueRef = $"notif-audit-ignore-{Guid.NewGuid():N}";
        var notification = new Notification(
            "1",
            NotificationType.LowStock,
            "Audit Ignore Test",
            "Should not create an audit log",
            "/products",
            uniqueRef);

        db.Notifications.Add(notification);
        await db.SaveChangesAsync();

        notification.MarkAsRead();
        await db.SaveChangesAsync();

        var auditExists = await db.AuditLogs
            .AsNoTracking()
            .AnyAsync(a => a.EntityType == "Notification" && a.EntityId == notification.Id.ToString());

        Assert.False(auditExists);
    }

    [Fact]
    public async Task DashboardSummary_RespectsRolePermissions_AndReturnsRealAggregates()
    {
        using var adminClient = await AuthCookieTestHelper.CreateAuthenticatedClientAsync(
            _factory,
            forwardedIp: "10.0.2.10");

        // Admin receives all 4 sections
        var adminResp = await adminClient.GetAsync("/api/reports/dashboard");
        Assert.Equal(HttpStatusCode.OK, adminResp.StatusCode);

        var adminSummary = await adminResp.Content.ReadFromJsonAsync<DashboardSummaryDto>(JsonOptions);
        Assert.NotNull(adminSummary);
        Assert.NotNull(adminSummary.Sales);
        Assert.NotNull(adminSummary.Inventory);
        Assert.NotNull(adminSummary.Finance);
        Assert.NotNull(adminSummary.Purchasing);
        Assert.True(adminSummary.Inventory.TotalActiveProducts >= 0);

        // Create an HR-only user (no Orders/Products/Invoices/POs/Reports permissions)
        var rolesResponse = await adminClient.GetAsync("/api/admin/roles?page=1&pageSize=20");
        Assert.Equal(HttpStatusCode.OK, rolesResponse.StatusCode);
        var roles = await rolesResponse.Content.ReadFromJsonAsync<PagedResult<RoleItem>>(JsonOptions);
        var hrRole = Assert.Single(roles!.Items, r => r.Name == "HR");

        var hrEmail = $"hr-dash-{Guid.NewGuid():N}@erpco.com";
        const string password = "Password123!";
        var createHr = await adminClient.PostAsJsonAsync("/api/admin/users", new
        {
            FirstName = "HR",
            LastName = "Dashboard",
            Email = hrEmail,
            Password = password,
            RoleId = hrRole.Id
        });
        Assert.Equal(HttpStatusCode.Created, createHr.StatusCode);

        using var hrClient = await AuthCookieTestHelper.CreateAuthenticatedClientAsync(
            _factory,
            email: hrEmail,
            password: password,
            forwardedIp: "10.0.2.11");

        var hrResp = await hrClient.GetAsync("/api/reports/dashboard");
        Assert.Equal(HttpStatusCode.OK, hrResp.StatusCode);

        var hrSummary = await hrResp.Content.ReadFromJsonAsync<DashboardSummaryDto>(JsonOptions);
        Assert.NotNull(hrSummary);
        Assert.Null(hrSummary.Sales);
        Assert.Null(hrSummary.Inventory);
        Assert.Null(hrSummary.Finance);
        Assert.Null(hrSummary.Purchasing);
    }

    [Fact]
    public async Task ReportsAndCsvExport_ReturnValidDataWithUtf8Bom_AndEnforcePermissions()
    {
        using var adminClient = await AuthCookieTestHelper.CreateAuthenticatedClientAsync(
            _factory,
            forwardedIp: "10.0.2.12");

        // 1. Sales report across day / week / month
        foreach (var groupBy in new[] { "day", "week", "month" })
        {
            var salesResp = await adminClient.GetAsync($"/api/reports/sales?groupBy={groupBy}");
            Assert.Equal(HttpStatusCode.OK, salesResp.StatusCode);
            var sales = await salesResp.Content.ReadFromJsonAsync<SalesReportDto>(JsonOptions);
            Assert.NotNull(sales);
            Assert.Equal(groupBy, sales.GroupBy);
        }

        // 2. Inventory report
        var invResp = await adminClient.GetAsync("/api/reports/inventory?lowStockOnly=false");
        Assert.Equal(HttpStatusCode.OK, invResp.StatusCode);
        var inv = await invResp.Content.ReadFromJsonAsync<InventoryReportDto>(JsonOptions);
        Assert.NotNull(inv);

        // 3. Invoices & AR aging report
        var invoicesResp = await adminClient.GetAsync("/api/reports/invoices");
        Assert.Equal(HttpStatusCode.OK, invoicesResp.StatusCode);
        var invoices = await invoicesResp.Content.ReadFromJsonAsync<InvoicesReportDto>(JsonOptions);
        Assert.NotNull(invoices);
        Assert.Equal(5, invoices.ByStatus.Count);
        Assert.Equal(4, invoices.AgingBuckets.Count);

        // 4. CSV Exports include UTF-8 BOM and valid headers
        foreach (var (reportType, expectedHeader) in new[]
        {
            ("sales", "Section,Period / Product"),
            ("inventory", "ID,SKU,Name,Category"),
            ("invoices", "Section,Label,Count,Total Amount (EGP)")
        })
        {
            var csvResp = await adminClient.GetAsync($"/api/reports/{reportType}/export");
            Assert.Equal(HttpStatusCode.OK, csvResp.StatusCode);
            Assert.Equal("text/csv", csvResp.Content.Headers.ContentType?.MediaType);

            var bytes = await csvResp.Content.ReadAsByteArrayAsync();
            Assert.True(bytes.Length >= 3);
            Assert.Equal(0xEF, bytes[0]);
            Assert.Equal(0xBB, bytes[1]);
            Assert.Equal(0xBF, bytes[2]);

            var text = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
            Assert.StartsWith(expectedHeader, text, StringComparison.Ordinal);
        }

        // 5. Unauthorized role (Sales lacks Reports.Read) gets 403 Forbidden
        var rolesResponse = await adminClient.GetAsync("/api/admin/roles?page=1&pageSize=20");
        var roles = await rolesResponse.Content.ReadFromJsonAsync<PagedResult<RoleItem>>(JsonOptions);
        var salesRole = Assert.Single(roles!.Items, r => r.Name == "Sales");

        var salesEmail = $"sales-norep-{Guid.NewGuid():N}@erpco.com";
        const string password = "Password123!";
        var createSales = await adminClient.PostAsJsonAsync("/api/admin/users", new
        {
            FirstName = "Sales",
            LastName = "NoReports",
            Email = salesEmail,
            Password = password,
            RoleId = salesRole.Id
        });
        Assert.Equal(HttpStatusCode.Created, createSales.StatusCode);

        using var salesClient = await AuthCookieTestHelper.CreateAuthenticatedClientAsync(
            _factory,
            email: salesEmail,
            password: password,
            forwardedIp: "10.0.2.13");

        Assert.Equal(HttpStatusCode.Forbidden, (await salesClient.GetAsync("/api/reports/sales")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await salesClient.GetAsync("/api/reports/inventory")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await salesClient.GetAsync("/api/reports/invoices")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await salesClient.GetAsync("/api/reports/sales/export")).StatusCode);
    }

    [Fact]
    public async Task StoredProcedure_MarkOverdueInvoices_AtomicallyUpdatesAndReturnsRows()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var invoiceRepo = scope.ServiceProvider.GetRequiredService<ERP.Application.Abstractions.Repositories.IInvoiceRepository>();

        var customerId = await db.Customers.AsNoTracking().Select(c => c.Id).FirstAsync();
        var invoice = new ERP.Domain.Sales.Invoices.Invoice(null, customerId, DateTime.UtcNow.Date.AddDays(5));
        invoice.AddLine("Stored Proc Overdue Test", 1, 750m, 14m);
        invoice.Send();
        typeof(ERP.Domain.Sales.Invoices.Invoice).GetProperty(nameof(ERP.Domain.Sales.Invoices.Invoice.DueDate))!
            .SetValue(invoice, DateTime.UtcNow.Date.AddDays(-3));

        db.Invoices.Add(invoice);
        await db.SaveChangesAsync();

        var marked = await invoiceRepo.MarkOverdueSentInvoicesAsync(DateTime.UtcNow);
        var match = Assert.Single(marked, m => m.Id == invoice.Id);
        Assert.Equal(customerId, match.CustomerId);
        Assert.Equal(855m, match.TotalAmount);

        var persisted = await db.Invoices.AsNoTracking().FirstAsync(i => i.Id == invoice.Id);
        Assert.Equal(ERP.Domain.Sales.Invoices.InvoiceStatus.Overdue, persisted.Status);
        Assert.Equal("System", persisted.LastModifiedBy);
    }

    private sealed record RoleItem(int Id, string Name);
}
