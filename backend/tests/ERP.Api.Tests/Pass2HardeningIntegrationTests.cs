namespace ERP.Api.Tests;

using System.Net.Http.Headers;

using ERP.Domain.Identity.Roles;
using ERP.Infrastructure.Identity;
using ERP.Infrastructure.Persistence;

using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

public sealed class Pass2HardeningIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public Pass2HardeningIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private static async Task<string> LoginAndGetAccessTokenAsync(HttpClient client, string email, string password)
    {
        var resp = await client.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = password });
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var (auth, _, _) = await AuthCookieTestHelper.ReadAuthResponseAsync(resp);
        return auth.AccessToken;
    }

    [Fact]
    public async Task UpdateProduct_WithStaleRowVersion_Returns409Conflict()
    {
        using var client = _factory.CreateClient();
        var token = await LoginAndGetAccessTokenAsync(client, "admin@erpco.com", "Admin123456");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        int categoryId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            categoryId = await db.Categories.Select(c => c.Id).FirstAsync();
        }

        var sku = $"CONC-{Guid.NewGuid():N}"[..16];
        var createResp = await client.PostAsJsonAsync("/api/products", new
        {
            Name = "Concurrency Test Product",
            Sku = sku,
            CategoryId = categoryId,
            UnitPrice = 100m,
            CostPrice = 60m,
            InitialStockQuantity = 10,
            ReorderLevel = 2
        });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var productId = (await createResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        try
        {
            var getResp = await client.GetAsync($"/api/products/{productId}");
            Assert.Equal(HttpStatusCode.OK, getResp.StatusCode);
            var productJson = await getResp.Content.ReadFromJsonAsync<JsonElement>();
            var originalRowVersion = productJson.GetProperty("rowVersion").GetString();
            Assert.False(string.IsNullOrWhiteSpace(originalRowVersion));

            // First update succeeds and advances RowVersion
            var firstUpdate = await client.PutAsJsonAsync($"/api/products/{productId}", new
            {
                Name = "Concurrency Test Product v2",
                Sku = sku,
                CategoryId = categoryId,
                UnitPrice = 110m,
                CostPrice = 60m,
                ReorderLevel = 2,
                RowVersion = originalRowVersion
            });
            Assert.Equal(HttpStatusCode.NoContent, firstUpdate.StatusCode);

            // Second update with stale originalRowVersion must fail with 409 Conflict
            var staleUpdate = await client.PutAsJsonAsync($"/api/products/{productId}", new
            {
                Name = "Concurrency Test Product stale",
                Sku = sku,
                CategoryId = categoryId,
                UnitPrice = 120m,
                CostPrice = 60m,
                ReorderLevel = 2,
                RowVersion = originalRowVersion
            });
            Assert.Equal(HttpStatusCode.Conflict, staleUpdate.StatusCode);
        }
        finally
        {
            await client.DeleteAsync($"/api/products/{productId}");
        }
    }

    [Fact]
    public async Task GenerateInvoice_TwiceForSameOrder_Returns409Conflict()
    {
        using var client = _factory.CreateClient();
        var token = await LoginAndGetAccessTokenAsync(client, "admin@erpco.com", "Admin123456");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        int customerId;
        int productId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            customerId = await db.Customers.Select(c => c.Id).FirstAsync();
            productId = await db.Products.Where(p => p.StockQuantity >= 5).Select(p => p.Id).FirstAsync();
        }

        var orderResp = await client.PostAsJsonAsync("/api/orders", new
        {
            CustomerId = customerId,
            PaymentMethod = "Cash",
            ShippingAddress = "123 Concurrency St",
            Lines = new[] { new { ProductId = productId, Quantity = 1, UnitPrice = 10m, DiscountPercentage = 0m } }
        });
        Assert.Equal(HttpStatusCode.Created, orderResp.StatusCode);
        var orderId = (await orderResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        int? invoiceId = null;
        try
        {
            var dueDate = DateTime.UtcNow.Date.AddDays(14);
            var firstInvoice = await client.PostAsJsonAsync("/api/invoices/generate", new
            {
                OrderId = orderId,
                DueDate = dueDate
            });
            Assert.Equal(HttpStatusCode.Created, firstInvoice.StatusCode);
            invoiceId = (await firstInvoice.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

            var duplicateInvoice = await client.PostAsJsonAsync("/api/invoices/generate", new
            {
                OrderId = orderId,
                DueDate = dueDate
            });
            Assert.Equal(HttpStatusCode.Conflict, duplicateInvoice.StatusCode);
        }
        finally
        {
            if (invoiceId.HasValue)
            {
                await client.DeleteAsync($"/api/invoices/{invoiceId.Value}");
            }
            await client.DeleteAsync($"/api/orders/{orderId}");
        }
    }

    [Fact]
    public async Task FinanceRole_HasBackfilledReportsReadPermission_AndCanAccessSalesReport()
    {
        using var client = _factory.CreateClient();
        string financeEmail;

        using (var scope = _factory.Services.CreateScope())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var financeUsers = await userManager.GetUsersInRoleAsync(RoleConstants.Finance);
            var activeFinance = financeUsers.First(u => u.IsActive && !u.IsDeleted && !string.IsNullOrWhiteSpace(u.Email));
            financeEmail = activeFinance.Email!;
        }

        var token = await LoginAndGetAccessTokenAsync(client, financeEmail, "Password123!");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var reportResp = await client.GetAsync("/api/reports/sales");
        Assert.Equal(HttpStatusCode.OK, reportResp.StatusCode);
    }
}
