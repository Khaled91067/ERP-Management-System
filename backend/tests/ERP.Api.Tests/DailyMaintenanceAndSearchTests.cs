using ERP.Application.Abstractions;
using ERP.Application.Abstractions.Caching;
using ERP.Application.Abstractions.Communications;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Models;
using ERP.Domain.Identity.Permissions;
using ERP.Domain.Identity.Users;
using ERP.Domain.Notifications;
using ERP.Domain.Sales.Invoices;
using ERP.Infrastructure.Services;

using Microsoft.Extensions.Logging.Abstractions;

namespace ERP.Api.Tests;

public sealed class DailyMaintenanceAndSearchTests : IClassFixture<IntegrationTestWebApplicationFactory>
{
    private readonly IntegrationTestWebApplicationFactory _factory;

    public DailyMaintenanceAndSearchTests(IntegrationTestWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task DailyMaintenanceBackgroundService_MarksOverdueInvoices_AndPurgesExpiredOrOldRevokedTokens()
    {
        var pastDueSentInvoice = new Invoice(null, 1, DateTime.UtcNow.Date.AddDays(5));
        typeof(Invoice).GetProperty(nameof(Invoice.Id))!.SetValue(pastDueSentInvoice, 101);
        pastDueSentInvoice.AddLine("Service", 1, 500m, 14m);
        pastDueSentInvoice.Send();
        typeof(Invoice).GetProperty(nameof(Invoice.DueDate))!.SetValue(pastDueSentInvoice, DateTime.UtcNow.Date.AddDays(-2));

        var futureSentInvoice = new Invoice(null, 1, DateTime.UtcNow.Date.AddDays(10));
        typeof(Invoice).GetProperty(nameof(Invoice.Id))!.SetValue(futureSentInvoice, 102);
        futureSentInvoice.AddLine("Future", 1, 200m, 14m);
        futureSentInvoice.Send();

        var expiredToken = new RefreshToken("hash-expired", 1, DateTime.UtcNow.AddHours(-1));
        var oldRevokedToken = new RefreshToken("hash-old-revoked", 1, DateTime.UtcNow.AddDays(5));
        oldRevokedToken.Revoke();
        typeof(RefreshToken).GetProperty(nameof(RefreshToken.RevokedAt))!.SetValue(oldRevokedToken, DateTime.UtcNow.AddDays(-10));

        var activeToken = new RefreshToken("hash-active", 1, DateTime.UtcNow.AddDays(5));
        var recentRevokedToken = new RefreshToken("hash-recent-revoked", 1, DateTime.UtcNow.AddDays(5));
        recentRevokedToken.Revoke();

        var invoiceRepo = new StubInvoiceRepository(pastDueSentInvoice, futureSentInvoice);
        var refreshRepo = new StubRefreshTokenRepository(expiredToken, oldRevokedToken, activeToken, recentRevokedToken);
        var uow = new StubUnitOfWork();
        var cache = new StubCacheService();
        var dispatcher = new SpyNotificationDispatcher();

        var services = new ServiceCollection();
        services.AddScoped<IInvoiceRepository>(_ => invoiceRepo);
        services.AddScoped<IRefreshTokenRepository>(_ => refreshRepo);
        services.AddScoped<IUnitOfWork>(_ => uow);
        services.AddScoped<ICacheService>(_ => cache);
        services.AddScoped<INotificationDispatcher>(_ => dispatcher);
        using var provider = services.BuildServiceProvider();

        var worker = new DailyMaintenanceBackgroundService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<DailyMaintenanceBackgroundService>.Instance);

        await worker.RunMaintenanceCycleAsync(CancellationToken.None);

        Assert.Equal(InvoiceStatus.Overdue, pastDueSentInvoice.Status);
        Assert.Equal(InvoiceStatus.Sent, futureSentInvoice.Status);
        Assert.Equal(2, refreshRepo.Tokens.Count);
        Assert.Contains(refreshRepo.Tokens, t => t.TokenHash == "hash-active");
        Assert.Contains(refreshRepo.Tokens, t => t.TokenHash == "hash-recent-revoked");
        Assert.Equal(1, uow.SaveCount);
        Assert.Contains("Finance:Invoices", cache.RemovedPrefixes);
        Assert.Contains("Finance:Invoice:101", cache.RemovedKeys);
        Assert.Contains(dispatcher.PermissionNotifications, n =>
            n.Permission == Permissions.Invoices.Pay &&
            n.Type == NotificationType.InvoiceOverdue &&
            n.ReferenceKey == "invoice-overdue-101" &&
            n.ActionRoute == "/invoices");
    }

    [Fact]
    public async Task DailyMaintenanceBackgroundService_SwallowsTransientExceptions_WithoutCrashingHost()
    {
        var services = new ServiceCollection();
        services.AddScoped<IInvoiceRepository>(_ => throw new InvalidOperationException("Simulated transient DB failure"));
        using var provider = services.BuildServiceProvider();

        var worker = new DailyMaintenanceBackgroundService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<DailyMaintenanceBackgroundService>.Instance);

        var exception = await Record.ExceptionAsync(() => worker.RunMaintenanceCycleAsync(CancellationToken.None));
        Assert.Null(exception);
    }

    [Fact]
    public async Task SearchEndpoints_WithEmailValueConverter_TranslateCleanlyOnSqlServer()
    {
        using var client = await AuthCookieTestHelper.CreateAuthenticatedClientAsync(
            _factory,
            forwardedIp: "10.0.0.99");

        var customersResponse = await client.GetAsync("/api/customers?search=com");
        var suppliersResponse = await client.GetAsync("/api/suppliers?search=com");
        var employeesResponse = await client.GetAsync("/api/employees?search=com");

        Assert.Equal(HttpStatusCode.OK, customersResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, suppliersResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, employeesResponse.StatusCode);
    }

    [Fact]
    public async Task NotificationsApi_EnforcesUserIsolation_AndDeduplicatesUnreadByReferenceKey()
    {
        using var adminClient = await AuthCookieTestHelper.CreateAuthenticatedClientAsync(
            _factory, "admin@erpco.com", "Admin123456", forwardedIp: "10.0.1.10");
        using var salesClient = await AuthCookieTestHelper.CreateAuthenticatedClientAsync(
            _factory, "sara.ibrahim@erpco.com", "Password123!", forwardedIp: "10.0.1.11");

        var uniqueRef = $"low-stock-test-{Guid.NewGuid():N}";
        using (var scope = _factory.Services.CreateScope())
        {
            var dispatcher = scope.ServiceProvider.GetRequiredService<INotificationDispatcher>();
            await dispatcher.NotifyUsersWithPermissionAsync(
                Permissions.PurchaseOrders.Write,
                NotificationType.LowStock,
                "Low Stock Test",
                "Test product dropped below reorder level.",
                "/products",
                uniqueRef);

            // Second call with identical referenceKey must be deduplicated
            await dispatcher.NotifyUsersWithPermissionAsync(
                Permissions.PurchaseOrders.Write,
                NotificationType.LowStock,
                "Low Stock Test",
                "Duplicate should be skipped.",
                "/products",
                uniqueRef);
        }

        var adminListResp = await adminClient.GetAsync("/api/notifications?unreadOnly=true&page=1&pageSize=50");
        Assert.Equal(HttpStatusCode.OK, adminListResp.StatusCode);
        var adminJson = System.Text.Json.JsonDocument.Parse(await adminListResp.Content.ReadAsStringAsync());
        var matching = adminJson.RootElement.GetProperty("items")
            .EnumerateArray()
            .Where(i => i.GetProperty("referenceKey").GetString() == uniqueRef)
            .ToList();
        Assert.Single(matching);
        var notificationId = matching[0].GetProperty("id").GetInt32();

        // Another user (Sales) cannot mark Admin's notification as read
        var forbiddenResp = await salesClient.PatchAsync($"/api/notifications/{notificationId}/read", null);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenResp.StatusCode);

        // Owner (Admin) can mark it as read
        var readResp = await adminClient.PatchAsync($"/api/notifications/{notificationId}/read", null);
        Assert.Equal(HttpStatusCode.NoContent, readResp.StatusCode);
    }

    [Fact]
    public async Task StatusUpdateEndpoints_AcceptStringEnums_ForOrdersAndPurchaseOrders()
    {
        using var adminClient = await AuthCookieTestHelper.CreateAuthenticatedClientAsync(
            _factory, "admin@erpco.com", "Admin123456", forwardedIp: "10.0.1.20");

        // 1. Create an Order and transition status via PUT /api/orders/{id}/status using string enum values
        var customersJson = await adminClient.GetFromJsonAsync<System.Text.Json.JsonElement>("/api/customers?pageSize=1");
        var customerId = customersJson.GetProperty("items")[0].GetProperty("id").GetInt32();

        var productsJson = await adminClient.GetFromJsonAsync<System.Text.Json.JsonElement>("/api/products?pageSize=20");
        var productId = productsJson.GetProperty("items")
            .EnumerateArray()
            .Last(p => p.GetProperty("stockQuantity").GetInt32() > 0)
            .GetProperty("id")
            .GetInt32();

        var createOrderResp = await adminClient.PostAsJsonAsync("/api/orders", new
        {
            CustomerId = customerId,
            PaymentMethod = "Cash",
            ShippingAddress = "10 Nile Corniche, Cairo",
            Lines = new[] { new { ProductId = productId, Quantity = 1, UnitPrice = 100m, DiscountPercentage = 0m } }
        });
        Assert.Equal(HttpStatusCode.Created, createOrderResp.StatusCode);
        var orderId = (await createOrderResp.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("id").GetInt32();

        var shipOrderResp = await adminClient.PutAsJsonAsync($"/api/orders/{orderId}/status", new
        {
            OrderId = orderId,
            Status = "Shipped"
        });
        Assert.Equal(HttpStatusCode.NoContent, shipOrderResp.StatusCode);

        var cancelOrderResp = await adminClient.PutAsJsonAsync($"/api/orders/{orderId}/status", new
        {
            OrderId = orderId,
            Status = "Cancelled"
        });
        Assert.Equal(HttpStatusCode.NoContent, cancelOrderResp.StatusCode);

        // 2. Create a Purchase Order and transition status via PUT /api/purchase-orders/{id}/status
        var suppliersJson = await adminClient.GetFromJsonAsync<System.Text.Json.JsonElement>("/api/suppliers?pageSize=1");
        var supplierId = suppliersJson.GetProperty("items")[0].GetProperty("id").GetInt32();

        var createPoResp = await adminClient.PostAsJsonAsync("/api/purchase-orders", new
        {
            SupplierId = supplierId,
            ExpectedDelivery = DateTime.UtcNow.AddDays(5),
            Lines = new[] { new { ProductId = productId, Quantity = 1, UnitCost = 50m } }
        });
        Assert.Equal(HttpStatusCode.Created, createPoResp.StatusCode);
        var poId = (await createPoResp.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("id").GetInt32();

        var submitPoResp = await adminClient.PutAsJsonAsync($"/api/purchase-orders/{poId}/status", new { Status = "Submitted" });
        Assert.Equal(HttpStatusCode.NoContent, submitPoResp.StatusCode);

        var cancelPoResp = await adminClient.PutAsJsonAsync($"/api/purchase-orders/{poId}/status", new { Status = "Cancelled" });
        Assert.Equal(HttpStatusCode.NoContent, cancelPoResp.StatusCode);
    }

    private sealed class SpyNotificationDispatcher : INotificationDispatcher
    {
        public List<(string Permission, NotificationType Type, string Title, string Message, string? ActionRoute, string? ReferenceKey)> PermissionNotifications { get; } = [];

        public Task NotifyUserAsync(string userId, NotificationType type, string title, string message, string? actionRoute = null, string? referenceKey = null, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task NotifyUsersWithPermissionAsync(string permission, NotificationType type, string title, string message, string? actionRoute = null, string? referenceKey = null, CancellationToken cancellationToken = default)
        {
            PermissionNotifications.Add((permission, type, title, message, actionRoute, referenceKey));
            return Task.CompletedTask;
        }
    }

    private sealed class StubUnitOfWork : IUnitOfWork
    {
        public int SaveCount { get; private set; }
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCount++;
            return Task.FromResult(1);
        }
    }

    private sealed class StubCacheService : ICacheService
    {
        public List<string> RemovedKeys { get; } = [];
        public List<string> RemovedPrefixes { get; } = [];
        public Task RemoveAsync(string key, CancellationToken cancellationToken = default) { RemovedKeys.Add(key); return Task.CompletedTask; }
        public Task RemoveByPrefixAsync(string prefix, CancellationToken cancellationToken = default) { RemovedPrefixes.Add(prefix); return Task.CompletedTask; }
        public Task<T> GetOrCreateAsync<T>(string key, Func<CancellationToken, Task<T>> factory, TimeSpan? expiration = null, CancellationToken cancellationToken = default) => factory(cancellationToken);
    }

    private sealed class StubInvoiceRepository(params Invoice[] invoices) : IInvoiceRepository
    {
        private readonly List<Invoice> _items = [.. invoices];
        public Task<Invoice?> GetByIdAsync(int id, CancellationToken cancellationToken = default) => Task.FromResult(_items.FirstOrDefault(i => i.Id == id));
        public Task<Invoice?> GetByIdNoTrackingAsync(int id, CancellationToken cancellationToken = default) => GetByIdAsync(id, cancellationToken);
        public Task<Invoice?> GetByIdWithLinesAsync(int id, CancellationToken cancellationToken = default) => GetByIdAsync(id, cancellationToken);
        public Task<Invoice?> GetByIdWithLinesNoTrackingAsync(int id, CancellationToken cancellationToken = default) => GetByIdAsync(id, cancellationToken);
        public Task<PagedResult<Invoice>> GetPagedAsync(QueryOptions<Invoice>? options = null, int page = 1, int pageSize = 20, CancellationToken cancellationToken = default) => Task.FromResult(new PagedResult<Invoice>(_items, _items.Count, page, pageSize));
        public void Add(Invoice entity) => _items.Add(entity);
        public void Update(Invoice entity) { }
        public void Delete(Invoice entity) => _items.Remove(entity);
        public void SetOriginalRowVersion(Invoice entity, byte[] rowVersion) { }
        public Task<bool> ExistsNonCancelledForOrderAsync(int orderId, CancellationToken cancellationToken = default)
            => Task.FromResult(_items.Any(i => i.OrderId == orderId && i.Status != InvoiceStatus.Cancelled));

        public Task<IReadOnlyList<OverdueInvoiceResult>> MarkOverdueSentInvoicesAsync(DateTime utcNow, CancellationToken cancellationToken = default)
        {
            var todayUtc = utcNow.Date;
            var overdue = _items.Where(i => i.Status == InvoiceStatus.Sent && i.DueDate < todayUtc).ToList();
            foreach (var invoice in overdue)
            {
                invoice.MarkAsOverdue();
            }

            IReadOnlyList<OverdueInvoiceResult> result = overdue
                .Select(i => new OverdueInvoiceResult(i.Id, i.CustomerId, i.TotalAmount.Amount, i.DueDate))
                .ToList();
            return Task.FromResult(result);
        }
    }

    private sealed class StubRefreshTokenRepository(params RefreshToken[] tokens) : IRefreshTokenRepository
    {
        public List<RefreshToken> Tokens { get; } = [.. tokens];
        public Task<RefreshToken?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken) => Task.FromResult(Tokens.FirstOrDefault(t => t.TokenHash == tokenHash));
        public Task AddAsync(RefreshToken refreshToken, CancellationToken cancellationToken) { Tokens.Add(refreshToken); return Task.CompletedTask; }
        public Task RevokeAllForUsersAsync(IEnumerable<int> userIds, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task RevokeFamilyAsync(Guid tokenFamilyId, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<int> DeleteExpiredOrOldRevokedAsync(DateTime utcNow, TimeSpan revokedRetention, CancellationToken cancellationToken = default)
        {
            var cutoff = utcNow.Subtract(revokedRetention);
            return Task.FromResult(Tokens.RemoveAll(rt => rt.ExpiresAt < utcNow || (rt.RevokedAt != null && rt.RevokedAt < cutoff)));
        }
    }
}
