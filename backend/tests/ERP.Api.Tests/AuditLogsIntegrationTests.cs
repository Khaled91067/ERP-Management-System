using ERP.Application.Common.Models;
using ERP.Application.Features.AuditLogs.DTOs;
using ERP.Domain.AuditLogs;

namespace ERP.Api.Tests;

public sealed class AuditLogsIntegrationTests : IClassFixture<IntegrationTestWebApplicationFactory>
{
    private readonly IntegrationTestWebApplicationFactory _factory;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public AuditLogsIntegrationTests(IntegrationTestWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task CrudLifecycle_CreatesAccurateAuditLogs_WithRealEntityIdAndBeforeAfterDiffs()
    {
        using var adminClient = await AuthCookieTestHelper.CreateAuthenticatedClientAsync(
            _factory,
            forwardedIp: "10.0.1.10");

        var uniqueSuffix = Guid.NewGuid().ToString("N")[..8];
        var initialName = $"AuditCat-{uniqueSuffix}";
        var updatedName = $"AuditCat-Updated-{uniqueSuffix}";

        // 1. Create Category
        var createResponse = await adminClient.PostAsJsonAsync("/api/categories", new
        {
            Name = initialName,
            Description = "Initial audit description"
        });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var createdPayload = await createResponse.Content.ReadFromJsonAsync<IdPayload>(JsonOptions);
        Assert.NotNull(createdPayload);
        Assert.True(createdPayload.Id > 0);
        var entityId = createdPayload.Id.ToString();

        // 2. Update Category
        var updateResponse = await adminClient.PutAsJsonAsync($"/api/categories/{createdPayload.Id}", new
        {
            Name = updatedName,
            Description = "Updated audit description"
        });
        Assert.Equal(HttpStatusCode.NoContent, updateResponse.StatusCode);

        // 3. Soft-delete Category
        var deleteResponse = await adminClient.DeleteAsync($"/api/categories/{createdPayload.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        // 4. Query AuditLogs for this Category
        var logsResponse = await adminClient.GetAsync($"/api/audit-logs?entityType=Category&entityId={entityId}&pageSize=20");
        Assert.Equal(HttpStatusCode.OK, logsResponse.StatusCode);

        var paged = await logsResponse.Content.ReadFromJsonAsync<PagedResult<AuditLogDto>>(JsonOptions);
        Assert.NotNull(paged);
        Assert.True(paged.Items.Count >= 3);

        // Verify Created entry has real EntityId (never "0") and initial Name
        var createdLog = paged.Items.FirstOrDefault(l => l.Action == AuditActions.Created);
        Assert.NotNull(createdLog);
        Assert.Equal(entityId, createdLog.EntityId);
        Assert.NotEqual("0", createdLog.EntityId);
        Assert.Contains(initialName, createdLog.ChangesJson);

        // Verify Updated entry has old -> new diff for Name
        var updatedLog = paged.Items.FirstOrDefault(l => l.Action == AuditActions.Updated);
        Assert.NotNull(updatedLog);
        using (var doc = JsonDocument.Parse(updatedLog.ChangesJson))
        {
            Assert.True(doc.RootElement.TryGetProperty("Name", out var nameDiff));
            Assert.Equal(initialName, nameDiff.GetProperty("old").GetString());
            Assert.Equal(updatedName, nameDiff.GetProperty("new").GetString());
        }

        // Verify SoftDeleted entry captured IsDeleted false -> true
        var softDeletedLog = paged.Items.FirstOrDefault(l => l.Action == AuditActions.SoftDeleted);
        Assert.NotNull(softDeletedLog);
        using (var doc = JsonDocument.Parse(softDeletedLog.ChangesJson))
        {
            Assert.True(doc.RootElement.TryGetProperty("IsDeleted", out var deletedDiff));
            Assert.False(deletedDiff.GetProperty("old").GetBoolean());
            Assert.True(deletedDiff.GetProperty("new").GetBoolean());
        }
    }

    [Fact]
    public async Task UserCreation_RedactsSensitiveFields_AndExcludesConcurrencyStamp()
    {
        using var adminClient = await AuthCookieTestHelper.CreateAuthenticatedClientAsync(
            _factory,
            forwardedIp: "10.0.1.11");

        var uniqueSuffix = Guid.NewGuid().ToString("N")[..8];
        var email = $"audituser-{uniqueSuffix}@erpco.com";

        var rolesResponse = await adminClient.GetAsync("/api/admin/roles?page=1&pageSize=20");
        Assert.Equal(HttpStatusCode.OK, rolesResponse.StatusCode);
        var rolesPayload = await rolesResponse.Content.ReadFromJsonAsync<PagedResult<RoleItemPayload>>(JsonOptions);
        var salesRole = Assert.Single(rolesPayload!.Items, r => r.Name == "Sales");

        var createUserResponse = await adminClient.PostAsJsonAsync("/api/admin/users", new
        {
            FirstName = "Audit",
            LastName = "Tester",
            Email = email,
            Password = "Password123!",
            RoleId = salesRole.Id
        });
        Assert.Equal(HttpStatusCode.Created, createUserResponse.StatusCode);

        var createdUser = await createUserResponse.Content.ReadFromJsonAsync<IdPayload>(JsonOptions);
        Assert.NotNull(createdUser);
        Assert.True(createdUser.Id > 0);

        var logsResponse = await adminClient.GetAsync($"/api/audit-logs?entityType=User&entityId={createdUser.Id}&pageSize=10");
        Assert.Equal(HttpStatusCode.OK, logsResponse.StatusCode);

        var paged = await logsResponse.Content.ReadFromJsonAsync<PagedResult<AuditLogDto>>(JsonOptions);
        Assert.NotNull(paged);
        var createdLog = paged.Items.FirstOrDefault(l => l.Action == AuditActions.Created);
        Assert.NotNull(createdLog);

        using var doc = JsonDocument.Parse(createdLog.ChangesJson);
        Assert.True(doc.RootElement.TryGetProperty("PasswordHash", out var passwordHashDiff));
        Assert.Equal("[REDACTED]", passwordHashDiff.GetProperty("new").GetString());

        Assert.True(doc.RootElement.TryGetProperty("SecurityStamp", out var securityStampDiff));
        Assert.Equal("[REDACTED]", securityStampDiff.GetProperty("new").GetString());

        Assert.False(doc.RootElement.TryGetProperty("ConcurrencyStamp", out _));
        Assert.DoesNotContain("AQAAAA", createdLog.ChangesJson, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetAuditLogs_Returns403ForUnauthorizedUser_AndRejectsWriteMethods()
    {
        using var adminClient = await AuthCookieTestHelper.CreateAuthenticatedClientAsync(
            _factory,
            forwardedIp: "10.0.1.12");

        // Create a non-admin user without AuditLogs.Read permission
        var uniqueSuffix = Guid.NewGuid().ToString("N")[..8];
        var email = $"noaudit-{uniqueSuffix}@erpco.com";
        const string password = "Password123!";

        var rolesResponse = await adminClient.GetAsync("/api/admin/roles?page=1&pageSize=20");
        Assert.Equal(HttpStatusCode.OK, rolesResponse.StatusCode);
        var rolesPayload = await rolesResponse.Content.ReadFromJsonAsync<PagedResult<RoleItemPayload>>(JsonOptions);
        var salesRole = Assert.Single(rolesPayload!.Items, r => r.Name == "Sales");

        var createUserResponse = await adminClient.PostAsJsonAsync("/api/admin/users", new
        {
            FirstName = "NoAudit",
            LastName = "User",
            Email = email,
            Password = password,
            RoleId = salesRole.Id
        });
        Assert.Equal(HttpStatusCode.Created, createUserResponse.StatusCode);

        using var restrictedClient = await AuthCookieTestHelper.CreateAuthenticatedClientAsync(
            _factory,
            email: email,
            password: password,
            forwardedIp: "10.0.1.13");

        var forbiddenResponse = await restrictedClient.GetAsync("/api/audit-logs");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenResponse.StatusCode);

        // Verify AuditLogs endpoint is strictly read-only (POST not allowed)
        var postResponse = await adminClient.PostAsJsonAsync("/api/audit-logs", new { });
        Assert.Equal(HttpStatusCode.MethodNotAllowed, postResponse.StatusCode);
    }

    private sealed record IdPayload(int Id);
    private sealed record RoleItemPayload(int Id, string Name);
}
