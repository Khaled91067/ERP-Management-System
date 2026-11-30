namespace ERP.Api.Tests;

using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;

using ERP.Application.Common.Models;
using ERP.Application.Features.AuditLogs.DTOs;
using ERP.Application.Features.Webhooks.DTOs;
using ERP.Domain.AuditLogs;
using ERP.Domain.Webhooks;
using ERP.Infrastructure.Persistence;
using ERP.Infrastructure.Webhooks;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

public sealed class WebhooksIntegrationTests
    : IClassFixture<IntegrationTestWebApplicationFactory>,
      IClassFixture<CustomWebApplicationFactory>
{
    private readonly IntegrationTestWebApplicationFactory _integrationFactory;
    private readonly CustomWebApplicationFactory _authFactory;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public WebhooksIntegrationTests(
        IntegrationTestWebApplicationFactory integrationFactory,
        CustomWebApplicationFactory authFactory)
    {
        _integrationFactory = integrationFactory;
        _authFactory = authFactory;
    }

    [Fact]
    public void HmacWebhookSigner_ProducesDeterministicValidSignature()
    {
        var signer = new HmacWebhookSigner();
        const string secret = "whsec_test_secret_12345";
        const string payload = "{\"id\":\"evt_123\",\"event\":\"order.created\"}";
        const long timestamp = 1732980000L;

        var signature = signer.Sign(secret, payload, timestamp);

        var expectedHash = Convert.ToHexStringLower(
            HMACSHA256.HashData(
                Encoding.UTF8.GetBytes(secret),
                Encoding.UTF8.GetBytes($"{timestamp}.{payload}")));

        Assert.Equal(timestamp, signature.Timestamp);
        Assert.Equal($"t={timestamp},v1={expectedHash}", signature.SignatureHeader);
    }

    [Theory]
    [InlineData("http://127.0.0.1:5000/hook", "Development")]
    [InlineData("http://localhost:8080/hook", "Development")]
    [InlineData("https://10.0.0.5/hook", "Development")]
    [InlineData("https://192.168.1.1/hook", "Development")]
    [InlineData("http://169.254.169.254/latest/meta-data/", "Development")]
    [InlineData("https://user:pass@93.184.216.34/hook", "Development")]
    [InlineData("http://93.184.216.34/hook", "Production")]
    public async Task WebhookUrlValidator_RejectsSsrfAndInsecureUrls(string url, string environmentName)
    {
        var validator = new WebhookUrlValidator(new StubHostEnvironment(environmentName));
        var result = await validator.ValidateAsync(url);

        Assert.False(result.IsValid);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task WebhookUrlValidator_AllowsPublicHttpsIpInProduction()
    {
        var validator = new WebhookUrlValidator(new StubHostEnvironment(Environments.Production));
        var result = await validator.ValidateAsync("https://93.184.216.34/webhooks/erp");

        Assert.True(result.IsValid);
    }

    [Fact]
    public async Task WebhookEndpoint_FullLifecycle_SecretRedaction_TestAndRetry()
    {
        using var factory = _integrationFactory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Webhooks:EnableBackgroundWorker", "false");
        });

        using var adminClient = await AuthCookieTestHelper.CreateAuthenticatedClientAsync(
            factory,
            forwardedIp: "10.30.1.1");

        // 1. SSRF URL is rejected with 400 Bad Request
        var ssrfResponse = await adminClient.PostAsJsonAsync("/api/webhook-endpoints", new
        {
            Url = "http://127.0.0.1:5000/hook",
            EventTypes = new[] { WebhookEventTypes.OrderCreated },
            Description = "SSRF attempt",
            IsEnabled = true
        });
        Assert.Equal(HttpStatusCode.BadRequest, ssrfResponse.StatusCode);

        // 2. Register valid public IP endpoint -> returns one-time signingSecret
        var createResponse = await adminClient.PostAsJsonAsync("/api/webhook-endpoints", new
        {
            Url = "https://93.184.216.34/erp-webhook",
            EventTypes = new[] { WebhookEventTypes.OrderCreated, WebhookEventTypes.InvoicePaid },
            Description = "Integration test endpoint",
            IsEnabled = true
        });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var created = await createResponse.Content.ReadFromJsonAsync<CreateWebhookEndpointResponse>(JsonOptions);
        Assert.NotNull(created);
        Assert.True(created.Endpoint.Id > 0);
        Assert.StartsWith("whsec_", created.SigningSecret, StringComparison.Ordinal);

        var endpointId = created.Endpoint.Id;

        // 3. Subsequent GET never returns signingSecret or encryptedSecret
        var getRaw = await adminClient.GetStringAsync($"/api/webhook-endpoints/{endpointId}");
        Assert.DoesNotContain(created.SigningSecret, getRaw, StringComparison.Ordinal);
        Assert.DoesNotContain("signingSecret", getRaw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("encryptedSecret", getRaw, StringComparison.OrdinalIgnoreCase);

        // 4. Rotate secret -> returns a new distinct secret
        var rotateResponse = await adminClient.PostAsync($"/api/webhook-endpoints/{endpointId}/rotate-secret", null);
        Assert.Equal(HttpStatusCode.OK, rotateResponse.StatusCode);
        var rotated = await rotateResponse.Content.ReadFromJsonAsync<RotateWebhookSecretResponse>(JsonOptions);
        Assert.NotNull(rotated);
        Assert.StartsWith("whsec_", rotated.SigningSecret, StringComparison.Ordinal);
        Assert.NotEqual(created.SigningSecret, rotated.SigningSecret);

        // 5. AuditLogs recorded endpoint creation & rotation with EncryptedSecret redacted
        var auditResponse = await adminClient.GetAsync(
            $"/api/audit-logs?entityType=WebhookEndpoint&entityId={endpointId}&pageSize=20");
        Assert.Equal(HttpStatusCode.OK, auditResponse.StatusCode);
        var auditPage = await auditResponse.Content.ReadFromJsonAsync<PagedResult<AuditLogDto>>(JsonOptions);
        Assert.NotNull(auditPage);
        Assert.Contains(auditPage.Items, l => l.Action == AuditActions.Created);
        Assert.Contains(auditPage.Items, l => l.Action == AuditActions.Updated);

        foreach (var log in auditPage.Items)
        {
            Assert.DoesNotContain(created.SigningSecret, log.ChangesJson, StringComparison.Ordinal);
            Assert.DoesNotContain(rotated.SigningSecret, log.ChangesJson, StringComparison.Ordinal);
            if (log.ChangesJson.Contains("EncryptedSecret", StringComparison.Ordinal))
            {
                Assert.Contains("[REDACTED]", log.ChangesJson, StringComparison.Ordinal);
            }
        }

        // 6. Send test ping -> 202 Accepted and delivery appears in /deliveries
        var testResponse = await adminClient.PostAsync($"/api/webhook-endpoints/{endpointId}/test", null);
        Assert.Equal(HttpStatusCode.Accepted, testResponse.StatusCode);
        var testResult = await testResponse.Content.ReadFromJsonAsync<SendTestWebhookResponse>(JsonOptions);
        Assert.NotNull(testResult);
        Assert.True(testResult.DeliveryId > 0);

        var deliveriesResponse = await adminClient.GetAsync($"/api/webhook-endpoints/{endpointId}/deliveries");
        Assert.Equal(HttpStatusCode.OK, deliveriesResponse.StatusCode);
        var deliveriesPage = await deliveriesResponse.Content
            .ReadFromJsonAsync<PagedResult<WebhookDeliveryDto>>(JsonOptions);
        Assert.NotNull(deliveriesPage);
        Assert.Contains(deliveriesPage.Items, d =>
            d.Id == testResult.DeliveryId
            && d.EventType == WebhookEventTypes.WebhookTest
            && d.Status == nameof(WebhookDeliveryStatus.Pending));

        // 7. Mark delivery as Failed in DB, then verify POST /api/webhook-deliveries/{id}/retry re-queues it
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var delivery = await db.WebhookDeliveries.FirstAsync(d => d.Id == testResult.DeliveryId);
            var now = DateTime.UtcNow;
            for (var i = 0; i < delivery.MaxAttempts; i++)
            {
                delivery.MarkAttemptFailed(500, "Simulated failure", now);
            }
            Assert.Equal(WebhookDeliveryStatus.Failed, delivery.Status);
            await db.SaveChangesAsync();
        }

        var retryResponse = await adminClient.PostAsync($"/api/webhook-deliveries/{testResult.DeliveryId}/retry", null);
        Assert.Equal(HttpStatusCode.Accepted, retryResponse.StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var delivery = await db.WebhookDeliveries.AsNoTracking().FirstAsync(d => d.Id == testResult.DeliveryId);
            Assert.Equal(WebhookDeliveryStatus.Pending, delivery.Status);
            Assert.NotNull(delivery.NextAttemptAt);
        }

        // 8. Delete endpoint -> 204 NoContent
        var deleteResponse = await adminClient.DeleteAsync($"/api/webhook-endpoints/{endpointId}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
    }

    [Fact]
    public async Task NonAdminRole_ReturnsForbidden_OnWebhookEndpoints()
    {
        using var client = _authFactory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Test");
        client.DefaultRequestHeaders.Add("TestRole", "Sales");

        var response = await client.GetAsync("/api/webhook-endpoints");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private sealed class StubHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "ERP.Api.Tests";
        public string ContentRootPath { get; set; } = string.Empty;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
