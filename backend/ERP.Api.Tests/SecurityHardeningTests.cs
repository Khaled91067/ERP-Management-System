using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using ERP.Api.Controllers;
using ERP.Api.Infrastructure;
using ERP.Application.Abstractions;
using ERP.Application.Abstractions.Common;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Exceptions;
using ERP.Application.Common.Models;
using ERP.Application.Features.Authentication.DTOs;
using ERP.Application.Features.Identity.Commands;
using ERP.Application.Features.Identity.DTOs;
using ERP.Application.Features.Identity.Handlers;
using ERP.Domain.Identity.Permissions;
using ERP.Domain.Identity.Roles;
using ERP.Domain.Identity.Users;
using ERP.Domain.Shared.Exceptions;
using ERP.Infrastructure;
using ERP.Infrastructure.Authentication.Permissions;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

namespace ERP.Api.Tests;

public sealed class ProductionSecurityWebApplicationFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(Environments.Production);
        builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=(localdb)\\mssqllocaldb;Database=ERPDb;Trusted_Connection=True;TrustServerCertificate=True");
        builder.UseSetting("ConnectionStrings:RedisConnection", "");
        builder.UseSetting("Database:AutoMigrate", "false");
        builder.UseSetting("Security:EnableHttpsRedirection", "false");
        builder.UseSetting("Jwt:Secret", "TEST_PRODUCTION_JWT_SECRET_KEY_AT_LEAST_32_CHARS");
        builder.UseSetting("Jwt:Issuer", "ERP.Api");
        builder.UseSetting("Jwt:Audience", "ERP.Client");
        builder.UseSetting("Jwt:ExpiryMinutes", "60");
    }
}

public sealed class SecurityHardeningTests :
    IClassFixture<JwtWebApplicationFactory>,
    IClassFixture<ProductionSecurityWebApplicationFactory>
{
    private readonly JwtWebApplicationFactory _devFactory;
    private readonly ProductionSecurityWebApplicationFactory _prodFactory;

    public SecurityHardeningTests(
        JwtWebApplicationFactory devFactory,
        ProductionSecurityWebApplicationFactory prodFactory)
    {
        _devFactory = devFactory;
        _prodFactory = prodFactory;
    }

    [Fact]
    public void PermissionAuthorizationHandler_IsRegisteredAsSingleton()
    {
        var services = new ServiceCollection();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Server=(localdb)\\mssqllocaldb;Database=ERPDb;Trusted_Connection=True;TrustServerCertificate=True",
                ["ConnectionStrings:RedisConnection"] = "",
                ["Jwt:Secret"] = "THIS_IS_A_DEVELOPMENT_SECRET_KEY_32_CHARS_MINIMUM",
                ["Jwt:Issuer"] = "ERP.Api",
                ["Jwt:Audience"] = "ERP.Client",
                ["Jwt:ExpiryMinutes"] = "60"
            })
            .Build();

        services.AddInfrastructure(config);

        var descriptor = Assert.Single(
            services,
            d => d.ServiceType == typeof(IAuthorizationHandler) &&
                 d.ImplementationType == typeof(PermissionAuthorizationHandler));

        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
    }

    [Fact]
    public async Task Logout_RequiresAuthentication_AndEnforcesTokenOwnership()
    {
        using var anonClient = _devFactory.CreateClient();
        anonClient.DefaultRequestHeaders.Add("X-Forwarded-For", "10.20.0.1");

        var anonLogout = await anonClient.PostAsJsonAsync("/api/auth/logout", new
        {
            RefreshToken = "nonexistent-token"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, anonLogout.StatusCode);

        using var adminLoginClient = _devFactory.CreateClient();
        adminLoginClient.DefaultRequestHeaders.Add("X-Forwarded-For", "10.20.0.2");
        var adminLogin = await adminLoginClient.PostAsJsonAsync("/api/auth/login", new
        {
            Email = "admin@erpco.com",
            Password = "Admin123456"
        });
        Assert.Equal(HttpStatusCode.OK, adminLogin.StatusCode);
        var (adminAuth, _, _) = await AuthCookieTestHelper.ReadAuthResponseAsync(adminLogin);

        using var otherClient = _devFactory.CreateClient();
        otherClient.DefaultRequestHeaders.Add("X-Forwarded-For", "10.20.0.3");
        var otherLogin = await otherClient.PostAsJsonAsync("/api/auth/login", new
        {
            Email = "omar.saleh@erpco.com",
            Password = "Password123!"
        });
        Assert.Equal(HttpStatusCode.OK, otherLogin.StatusCode);
        var (_, otherRefreshToken, _) = await AuthCookieTestHelper.ReadAuthResponseAsync(otherLogin);

        // User A cannot revoke User B's refresh token (even when sent via Cookie)
        using var crossLogoutClient = _devFactory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        crossLogoutClient.DefaultRequestHeaders.Add("X-Forwarded-For", "10.20.0.4");
        crossLogoutClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);
        crossLogoutClient.DefaultRequestHeaders.Add("Cookie", $"{AuthController.RefreshTokenCookieName}={Uri.EscapeDataString(otherRefreshToken)}");
        var crossLogout = await crossLogoutClient.PostAsync("/api/auth/logout", null);
        Assert.Equal(HttpStatusCode.Forbidden, crossLogout.StatusCode);

        // User B's refresh token must remain valid
        var otherRefresh = await otherClient.PostAsync("/api/auth/refresh", null);
        Assert.Equal(HttpStatusCode.OK, otherRefresh.StatusCode);
        var (rotatedAuth, _, _) = await AuthCookieTestHelper.ReadAuthResponseAsync(otherRefresh);

        // User B can log out with their own HttpOnly cookie, which revokes it and clears the cookie
        otherClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", rotatedAuth.AccessToken);
        var ownLogout = await otherClient.PostAsync("/api/auth/logout", null);
        Assert.Equal(HttpStatusCode.OK, ownLogout.StatusCode);
        AuthCookieTestHelper.AssertRefreshCookieDeleted(ownLogout);

        var replayAfterLogout = await otherClient.PostAsync("/api/auth/refresh", null);
        Assert.Equal(HttpStatusCode.Unauthorized, replayAfterLogout.StatusCode);
    }

    [Fact]
    public async Task Logout_WithExpiredOrMissingBearerAndValidCookie_RevokesTokenAndDeletesCookie()
    {
        // Case A: Missing Authorization header + valid HttpOnly refresh cookie
        using var missingAuthLoginClient = _devFactory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        missingAuthLoginClient.DefaultRequestHeaders.Add("X-Forwarded-For", "10.20.5.1");

        var loginA = await missingAuthLoginClient.PostAsJsonAsync("/api/auth/login", new
        {
            Email = "omar.saleh@erpco.com",
            Password = "Password123!"
        });
        Assert.Equal(HttpStatusCode.OK, loginA.StatusCode);
        var (_, refreshTokenA, _) = await AuthCookieTestHelper.ReadAuthResponseAsync(loginA);

        using var logoutMissingAuthClient = _devFactory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        logoutMissingAuthClient.DefaultRequestHeaders.Add("X-Forwarded-For", "10.20.5.2");
        logoutMissingAuthClient.DefaultRequestHeaders.Add("Cookie", $"{AuthController.RefreshTokenCookieName}={Uri.EscapeDataString(refreshTokenA)}");

        var logoutMissingAuthResp = await logoutMissingAuthClient.PostAsync("/api/auth/logout", null);
        Assert.Equal(HttpStatusCode.OK, logoutMissingAuthResp.StatusCode);
        AuthCookieTestHelper.AssertRefreshCookieDeleted(logoutMissingAuthResp);

        var refreshAfterMissingAuthLogout = await logoutMissingAuthClient.PostAsync("/api/auth/refresh", null);
        Assert.Equal(HttpStatusCode.Unauthorized, refreshAfterMissingAuthLogout.StatusCode);

        // Case B: Expired/invalid Bearer header + valid HttpOnly refresh cookie
        using var expiredAuthLoginClient = _devFactory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        expiredAuthLoginClient.DefaultRequestHeaders.Add("X-Forwarded-For", "10.20.5.3");

        var loginB = await expiredAuthLoginClient.PostAsJsonAsync("/api/auth/login", new
        {
            Email = "omar.saleh@erpco.com",
            Password = "Password123!"
        });
        Assert.Equal(HttpStatusCode.OK, loginB.StatusCode);
        var (_, refreshTokenB, _) = await AuthCookieTestHelper.ReadAuthResponseAsync(loginB);

        using var logoutExpiredAuthClient = _devFactory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        logoutExpiredAuthClient.DefaultRequestHeaders.Add("X-Forwarded-For", "10.20.5.4");
        logoutExpiredAuthClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "expired.invalid.token");
        logoutExpiredAuthClient.DefaultRequestHeaders.Add("Cookie", $"{AuthController.RefreshTokenCookieName}={Uri.EscapeDataString(refreshTokenB)}");

        var logoutExpiredAuthResp = await logoutExpiredAuthClient.PostAsync("/api/auth/logout", null);
        Assert.Equal(HttpStatusCode.OK, logoutExpiredAuthResp.StatusCode);
        AuthCookieTestHelper.AssertRefreshCookieDeleted(logoutExpiredAuthResp);

        var refreshAfterExpiredAuthLogout = await logoutExpiredAuthClient.PostAsync("/api/auth/refresh", null);
        Assert.Equal(HttpStatusCode.Unauthorized, refreshAfterExpiredAuthLogout.StatusCode);
    }

    [Fact]
    public async Task PrivilegeEscalationGuards_BlockSelfElevation_RoleEscalation_AndRevokeAffectedTokens()
    {
        using var adminClient = _devFactory.CreateClient();
        adminClient.DefaultRequestHeaders.Add("X-Forwarded-For", "10.20.1.1");

        var adminLogin = await adminClient.PostAsJsonAsync("/api/auth/login", new
        {
            Email = "admin@erpco.com",
            Password = "Admin123456"
        });
        Assert.Equal(HttpStatusCode.OK, adminLogin.StatusCode);
        var (adminAuth, _, _) = await AuthCookieTestHelper.ReadAuthResponseAsync(adminLogin);
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);

        var rolesJson = await adminClient.GetFromJsonAsync<JsonElement>("/api/admin/roles?pageSize=50");
        var roles = rolesJson.GetProperty("items").Deserialize<List<RoleDto>>(
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        Assert.NotNull(roles);

        var adminRole = Assert.Single(roles, r => r.Name == RoleConstants.Administrator);
        var salesRole = Assert.Single(roles, r => r.Name == RoleConstants.Sales);

        // Find current admin user ID from Users list and verify self-role change is blocked
        var usersJson = await adminClient.GetFromJsonAsync<JsonElement>("/api/admin/users?search=admin@erpco.com&pageSize=10");
        var users = usersJson.GetProperty("items").Deserialize<List<UserDto>>(
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        Assert.NotNull(users);
        var currentAdmin = Assert.Single(users, u => u.Email == "admin@erpco.com");

        var selfRoleChange = await adminClient.PatchAsJsonAsync($"/api/admin/users/{currentAdmin.Id}/role", new
        {
            RoleId = salesRole.Id
        });
        Assert.Equal(HttpStatusCode.BadRequest, selfRoleChange.StatusCode);

        // Create delegated role with only Users & Roles permissions (not Administrator, not Invoices/Orders)
        var delegatedPerms = JsonSerializer.Serialize(new[]
        {
            Permissions.Users.Read,
            Permissions.Users.Write,
            Permissions.Roles.Read,
            Permissions.Roles.Write
        });

        int? delegatedRoleId = null;
        int? helperRoleId = null;
        int? delegatedUserId = null;
        int? targetUserId = null;

        try
        {
            var createDelegatedRole = await adminClient.PostAsJsonAsync("/api/admin/roles", new
            {
                Name = $"DelegatedIam-{Guid.NewGuid():N}",
                Permissions = delegatedPerms
            });
            Assert.Equal(HttpStatusCode.Created, createDelegatedRole.StatusCode);
            delegatedRoleId = (await createDelegatedRole.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

            var createHelperRole = await adminClient.PostAsJsonAsync("/api/admin/roles", new
            {
                Name = $"HelperRole-{Guid.NewGuid():N}",
                Permissions = JsonSerializer.Serialize(new[] { Permissions.Users.Read })
            });
            Assert.Equal(HttpStatusCode.Created, createHelperRole.StatusCode);
            helperRoleId = (await createHelperRole.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

            var delegatedEmail = $"delegated-{Guid.NewGuid():N}@erpco.com";
            var createDelegatedUser = await adminClient.PostAsJsonAsync("/api/admin/users", new
            {
                FirstName = "Delegated",
                LastName = "Manager",
                Email = delegatedEmail,
                Password = "DelegatedPass123",
                RoleId = delegatedRoleId.Value
            });
            Assert.Equal(HttpStatusCode.Created, createDelegatedUser.StatusCode);
            delegatedUserId = (await createDelegatedUser.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

            var targetEmail = $"target-{Guid.NewGuid():N}@erpco.com";
            var createTargetUser = await adminClient.PostAsJsonAsync("/api/admin/users", new
            {
                FirstName = "Target",
                LastName = "User",
                Email = targetEmail,
                Password = "TargetPass123",
                RoleId = helperRoleId.Value
            });
            Assert.Equal(HttpStatusCode.Created, createTargetUser.StatusCode);
            targetUserId = (await createTargetUser.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

            using var delegatedClient = _devFactory.CreateClient();
            delegatedClient.DefaultRequestHeaders.Add("X-Forwarded-For", "10.20.1.2");
            var delegatedLogin = await delegatedClient.PostAsJsonAsync("/api/auth/login", new
            {
                Email = delegatedEmail,
                Password = "DelegatedPass123"
            });
            Assert.Equal(HttpStatusCode.OK, delegatedLogin.StatusCode);
            var (delegatedAuth, _, _) = await AuthCookieTestHelper.ReadAuthResponseAsync(delegatedLogin);
            delegatedClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", delegatedAuth.AccessToken);

            // 1. Non-admin cannot create a user in Administrator role
            var createAdminUserAttempt = await delegatedClient.PostAsJsonAsync("/api/admin/users", new
            {
                FirstName = "Rogue",
                LastName = "Admin",
                Email = $"rogue-{Guid.NewGuid():N}@erpco.com",
                Password = "RoguePass123",
                RoleId = adminRole.Id
            });
            Assert.Equal(HttpStatusCode.Forbidden, createAdminUserAttempt.StatusCode);

            // 2. Non-admin cannot assign Administrator role to another user
            var elevateUserAttempt = await delegatedClient.PatchAsJsonAsync($"/api/admin/users/{targetUserId}/role", new
            {
                RoleId = adminRole.Id
            });
            Assert.Equal(HttpStatusCode.Forbidden, elevateUserAttempt.StatusCode);

            // 3. Non-admin cannot create a role named Administrator
            var createAdminRoleAttempt = await delegatedClient.PostAsJsonAsync("/api/admin/roles", new
            {
                Name = RoleConstants.Administrator,
                Permissions = delegatedPerms
            });
            Assert.Equal(HttpStatusCode.Forbidden, createAdminRoleAttempt.StatusCode);

            // 4. Non-admin cannot create a role with permissions they don't hold
            var createSuperRoleAttempt = await delegatedClient.PostAsJsonAsync("/api/admin/roles", new
            {
                Name = $"Super-{Guid.NewGuid():N}",
                Permissions = JsonSerializer.Serialize(new[] { Permissions.Orders.Write })
            });
            Assert.Equal(HttpStatusCode.Forbidden, createSuperRoleAttempt.StatusCode);

            // 5. Non-admin cannot modify their own role
            var modifyOwnRoleAttempt = await delegatedClient.PutAsJsonAsync($"/api/admin/roles/{delegatedRoleId}", new
            {
                Id = delegatedRoleId.Value,
                Name = $"DelegatedModified-{Guid.NewGuid():N}",
                Permissions = delegatedPerms
            });
            Assert.Equal(HttpStatusCode.Forbidden, modifyOwnRoleAttempt.StatusCode);

            // 6. Non-admin cannot escalate another role's permissions beyond their own
            var escalateOtherRoleAttempt = await delegatedClient.PutAsJsonAsync($"/api/admin/roles/{helperRoleId}", new
            {
                Id = helperRoleId.Value,
                Name = $"HelperEsc-{Guid.NewGuid():N}",
                Permissions = JsonSerializer.Serialize(new[] { Permissions.Invoices.Pay })
            });
            Assert.Equal(HttpStatusCode.Forbidden, escalateOtherRoleAttempt.StatusCode);

            // 7. Updating a role's permissions revokes active refresh tokens of users in that role
            using var targetClient = _devFactory.CreateClient();
            targetClient.DefaultRequestHeaders.Add("X-Forwarded-For", "10.20.1.3");
            var targetLogin = await targetClient.PostAsJsonAsync("/api/auth/login", new
            {
                Email = targetEmail,
                Password = "TargetPass123"
            });
            Assert.Equal(HttpStatusCode.OK, targetLogin.StatusCode);
            await AuthCookieTestHelper.ReadAuthResponseAsync(targetLogin);

            var validRoleUpdate = await delegatedClient.PutAsJsonAsync($"/api/admin/roles/{helperRoleId}", new
            {
                Id = helperRoleId.Value,
                Name = $"HelperUpdated-{Guid.NewGuid():N}",
                Permissions = JsonSerializer.Serialize(new[] { Permissions.Users.Read, Permissions.Roles.Read })
            });
            Assert.Equal(HttpStatusCode.NoContent, validRoleUpdate.StatusCode);

            var targetRefreshAfterRoleUpdate = await targetClient.PostAsync("/api/auth/refresh", null);
            Assert.Equal(HttpStatusCode.Unauthorized, targetRefreshAfterRoleUpdate.StatusCode);
        }
        finally
        {
            if (targetUserId.HasValue)
                await adminClient.DeleteAsync($"/api/admin/users/{targetUserId.Value}");
            if (delegatedUserId.HasValue)
                await adminClient.DeleteAsync($"/api/admin/users/{delegatedUserId.Value}");
            if (helperRoleId.HasValue)
                await adminClient.DeleteAsync($"/api/admin/roles/{helperRoleId.Value}");
            if (delegatedRoleId.HasValue)
                await adminClient.DeleteAsync($"/api/admin/roles/{delegatedRoleId.Value}");
        }
    }

    [Fact]
    public async Task LastAdministratorGuards_BlockDemoting_Deleting_OrRenamingLastAdmin()
    {
        var userRepo = new StubUserRepository(activeAdminCount: 1, targetRoles: [RoleConstants.Administrator]);
        var roleRepo = new StubRoleRepository(
            new RoleDto { Id = 1, Name = RoleConstants.Administrator, Permissions = "[]" },
            new RoleDto { Id = 2, Name = RoleConstants.Sales, Permissions = "[]" });
        var refreshRepo = new StubRefreshTokenRepository();
        var unitOfWork = new StubUnitOfWork();
        var adminUser = new StubCurrentUserService(userId: "99", roles: [RoleConstants.Administrator]);

        var changeRoleHandler = new ChangeUserRoleCommandHandler(userRepo, roleRepo, refreshRepo, adminUser, unitOfWork);
        await Assert.ThrowsAsync<BusinessRuleValidationException>(() =>
            changeRoleHandler.Handle(new ChangeUserRoleCommand(10, 2), CancellationToken.None));

        var deleteUserHandler = new DeleteUserCommandHandler(userRepo, refreshRepo, adminUser, unitOfWork);
        await Assert.ThrowsAsync<BusinessRuleValidationException>(() =>
            deleteUserHandler.Handle(new DeleteUserCommand(10), CancellationToken.None));

        var updateRoleHandler = new UpdateRoleCommandHandler(roleRepo, userRepo, refreshRepo, adminUser, unitOfWork);
        await Assert.ThrowsAsync<BusinessRuleValidationException>(() =>
            updateRoleHandler.Handle(new UpdateRoleCommand(1, "RenamedAdmin", "[]"), CancellationToken.None));
    }

    [Fact]
    public async Task ProductionPipeline_EmitsSecurityHeaders_AndGlobalExceptionHandlerSanitizesDetails()
    {
        using var prodClient = _prodFactory.CreateClient();
        prodClient.DefaultRequestHeaders.Add("X-Forwarded-For", "10.20.2.1");

        var response = await prodClient.GetAsync("/api/admin/users");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("DENY", Assert.Single(response.Headers.GetValues("X-Frame-Options")));
        Assert.Equal("no-referrer", Assert.Single(response.Headers.GetValues("Referrer-Policy")));
        Assert.Equal("default-src 'none'; frame-ancestors 'none'", Assert.Single(response.Headers.GetValues("Content-Security-Policy")));

        // Verify GlobalExceptionHandler suppresses InvalidOperationException details in Production
        var prodHandler = new GlobalExceptionHandler(
            NullLogger<GlobalExceptionHandler>.Instance,
            new StubHostEnvironment(Environments.Production));
        var prodContext = new DefaultHttpContext();
        prodContext.Response.Body = new MemoryStream();

        await prodHandler.TryHandleAsync(prodContext, new InvalidOperationException("Sensitive SQL detail"), CancellationToken.None);
        Assert.Equal(StatusCodes.Status500InternalServerError, prodContext.Response.StatusCode);
        prodContext.Response.Body.Position = 0;
        var prodBody = await JsonDocument.ParseAsync(prodContext.Response.Body);
        var prodDetail = prodBody.RootElement.GetProperty("detail").GetString();
        Assert.Equal("An unexpected internal server error occurred. Please try again later.", prodDetail);

        // Verify Development exposes InvalidOperationException details
        var devHandler = new GlobalExceptionHandler(
            NullLogger<GlobalExceptionHandler>.Instance,
            new StubHostEnvironment(Environments.Development));
        var devContext = new DefaultHttpContext();
        devContext.Response.Body = new MemoryStream();

        await devHandler.TryHandleAsync(devContext, new InvalidOperationException("Sensitive SQL detail"), CancellationToken.None);
        Assert.Equal(StatusCodes.Status500InternalServerError, devContext.Response.StatusCode);
        devContext.Response.Body.Position = 0;
        var devBody = await JsonDocument.ParseAsync(devContext.Response.Body);
        Assert.Equal("Sensitive SQL detail", devBody.RootElement.GetProperty("detail").GetString());

        // Verify ForbiddenException maps to 403 Forbidden
        var forbiddenContext = new DefaultHttpContext();
        forbiddenContext.Response.Body = new MemoryStream();
        await prodHandler.TryHandleAsync(forbiddenContext, new ForbiddenException("Access denied."), CancellationToken.None);
        Assert.Equal(StatusCodes.Status403Forbidden, forbiddenContext.Response.StatusCode);
    }

    [Fact]
    public async Task CreateOrder_EnforcesCatalogUnitPrice_IgnoringClientTampering()
    {
        using var adminClient = _devFactory.CreateClient();
        adminClient.DefaultRequestHeaders.Add("X-Forwarded-For", "10.20.3.1");

        var loginResp = await adminClient.PostAsJsonAsync("/api/auth/login", new
        {
            Email = "admin@erpco.com",
            Password = "Admin123456"
        });
        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
        var (auth, _, _) = await AuthCookieTestHelper.ReadAuthResponseAsync(loginResp);
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);

        var customersJson = await adminClient.GetFromJsonAsync<JsonElement>("/api/customers?pageSize=1");
        var customerId = customersJson.GetProperty("items")[0].GetProperty("id").GetInt32();

        var productsJson = await adminClient.GetFromJsonAsync<JsonElement>("/api/products?pageSize=20");
        var product = productsJson.GetProperty("items").EnumerateArray()
            .First(p => p.GetProperty("stockQuantity").GetInt32() > 0 && p.GetProperty("unitPrice").GetDecimal() > 1m);

        var productId = product.GetProperty("id").GetInt32();
        var catalogUnitPrice = product.GetProperty("unitPrice").GetDecimal();

        int? createdOrderId = null;
        try
        {
            var createOrderResp = await adminClient.PostAsJsonAsync("/api/orders", new
            {
                CustomerId = customerId,
                PaymentMethod = "Cash",
                ShippingAddress = "123 Security Test St",
                Lines = new[]
                {
                    new
                    {
                        ProductId = productId,
                        Quantity = 1,
                        UnitPrice = 0.01m,
                        DiscountPercentage = 0m
                    }
                }
            });
            Assert.Equal(HttpStatusCode.Created, createOrderResp.StatusCode);
            createdOrderId = (await createOrderResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

            var orderJson = await adminClient.GetFromJsonAsync<JsonElement>($"/api/orders/{createdOrderId.Value}");
            var lineUnitPrice = orderJson.GetProperty("lines")[0].GetProperty("unitPrice").GetDecimal();
            var totalAmount = orderJson.GetProperty("totalAmount").GetDecimal();

            Assert.Equal(catalogUnitPrice, lineUnitPrice);
            Assert.Equal(catalogUnitPrice, totalAmount);
        }
        finally
        {
            if (createdOrderId.HasValue)
            {
                await adminClient.DeleteAsync($"/api/orders/{createdOrderId.Value}");
            }
        }
    }

    [Fact]
    public async Task PurchaseOrder_EnforcesSegregationOfDuties_AndGranularApproveReceivePermissions()
    {
        using var purchasingClient = _devFactory.CreateClient();
        purchasingClient.DefaultRequestHeaders.Add("X-Forwarded-For", "10.20.4.1");
        var purchasingLogin = await purchasingClient.PostAsJsonAsync("/api/auth/login", new
        {
            Email = "purchasing@erpco.com",
            Password = "Password123!"
        });
        Assert.Equal(HttpStatusCode.OK, purchasingLogin.StatusCode);
        var (purchasingAuth, _, _) = await AuthCookieTestHelper.ReadAuthResponseAsync(purchasingLogin);
        purchasingClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", purchasingAuth.AccessToken);

        using var warehouseClient = _devFactory.CreateClient();
        warehouseClient.DefaultRequestHeaders.Add("X-Forwarded-For", "10.20.4.2");
        var warehouseLogin = await warehouseClient.PostAsJsonAsync("/api/auth/login", new
        {
            Email = "ahmed.nasser@erpco.com",
            Password = "Password123!"
        });
        Assert.Equal(HttpStatusCode.OK, warehouseLogin.StatusCode);
        var (warehouseAuth, _, _) = await AuthCookieTestHelper.ReadAuthResponseAsync(warehouseLogin);
        warehouseClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", warehouseAuth.AccessToken);

        using var salesClient = _devFactory.CreateClient();
        salesClient.DefaultRequestHeaders.Add("X-Forwarded-For", "10.20.4.3");
        var salesLogin = await salesClient.PostAsJsonAsync("/api/auth/login", new
        {
            Email = "sara.ibrahim@erpco.com",
            Password = "Password123!"
        });
        Assert.Equal(HttpStatusCode.OK, salesLogin.StatusCode);
        var (salesAuth, _, _) = await AuthCookieTestHelper.ReadAuthResponseAsync(salesLogin);
        salesClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", salesAuth.AccessToken);

        using var adminClient = _devFactory.CreateClient();
        adminClient.DefaultRequestHeaders.Add("X-Forwarded-For", "10.20.4.4");
        var adminLogin = await adminClient.PostAsJsonAsync("/api/auth/login", new
        {
            Email = "admin@erpco.com",
            Password = "Admin123456"
        });
        Assert.Equal(HttpStatusCode.OK, adminLogin.StatusCode);
        var (adminAuth, _, _) = await AuthCookieTestHelper.ReadAuthResponseAsync(adminLogin);
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);

        var suppliersJson = await purchasingClient.GetFromJsonAsync<JsonElement>("/api/suppliers?pageSize=1");
        var supplierId = suppliersJson.GetProperty("items")[0].GetProperty("id").GetInt32();

        var productsJson = await purchasingClient.GetFromJsonAsync<JsonElement>("/api/products?pageSize=1");
        var productId = productsJson.GetProperty("items")[0].GetProperty("id").GetInt32();

        var createPoResp = await purchasingClient.PostAsJsonAsync("/api/purchase-orders", new
        {
            SupplierId = supplierId,
            ExpectedDelivery = DateTime.UtcNow.AddDays(5),
            Lines = new[]
            {
                new { ProductId = productId, Quantity = 1, UnitCost = 10m }
            }
        });
        Assert.Equal(HttpStatusCode.Created, createPoResp.StatusCode);
        var poId = (await createPoResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        var stockIncreased = false;
        try
        {
            var submitResp = await purchasingClient.PatchAsJsonAsync($"/api/purchase-orders/{poId}/status", new { Status = "Submitted" });
            Assert.Equal(HttpStatusCode.NoContent, submitResp.StatusCode);

            // Creator cannot approve their own PO (4-eyes SoD)
            var selfApproveResp = await purchasingClient.PostAsync($"/api/purchase-orders/{poId}/approve", null);
            Assert.Equal(HttpStatusCode.BadRequest, selfApproveResp.StatusCode);

            // Sales & Warehouse cannot approve PO
            var salesApproveResp = await salesClient.PostAsync($"/api/purchase-orders/{poId}/approve", null);
            Assert.Equal(HttpStatusCode.Forbidden, salesApproveResp.StatusCode);

            var warehouseApproveResp = await warehouseClient.PostAsync($"/api/purchase-orders/{poId}/approve", null);
            Assert.Equal(HttpStatusCode.Forbidden, warehouseApproveResp.StatusCode);

            // Different authorized user (Admin) approves
            var adminApproveResp = await adminClient.PostAsync($"/api/purchase-orders/{poId}/approve", null);
            Assert.Equal(HttpStatusCode.NoContent, adminApproveResp.StatusCode);

            // Purchasing cannot receive PO via either endpoint
            var purchasingReceiveResp = await purchasingClient.PostAsync($"/api/purchase-orders/{poId}/receive", null);
            Assert.Equal(HttpStatusCode.Forbidden, purchasingReceiveResp.StatusCode);

            var purchasingPatchReceiveResp = await purchasingClient.PatchAsJsonAsync($"/api/purchase-orders/{poId}/status", new { Status = "Received" });
            Assert.Equal(HttpStatusCode.Forbidden, purchasingPatchReceiveResp.StatusCode);

            // Warehouse (with PurchaseOrders.Receive) can receive PO
            var warehouseReceiveResp = await warehouseClient.PostAsync($"/api/purchase-orders/{poId}/receive", null);
            Assert.Equal(HttpStatusCode.NoContent, warehouseReceiveResp.StatusCode);
            stockIncreased = true;

            var poJson = await purchasingClient.GetFromJsonAsync<JsonElement>($"/api/purchase-orders/{poId}");
            Assert.Equal("Received", poJson.GetProperty("status").GetString());
            Assert.NotEqual(JsonValueKind.Null, poJson.GetProperty("approvedByUserId").ValueKind);
            Assert.NotEqual(JsonValueKind.Null, poJson.GetProperty("receivedByUserId").ValueKind);
        }
        finally
        {
            if (stockIncreased)
            {
                await warehouseClient.PatchAsJsonAsync($"/api/products/{productId}/stock", new { QuantityChange = -1 });
            }
        }
    }

    private sealed class StubHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "ERP.Api";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class StubCurrentUserService(string userId, params string[] roles) : ICurrentUserService
    {
        public string? UserId => userId;
        public string? UserName => "admin@erpco.com";
        public bool IsInRole(string role) => roles.Contains(role, StringComparer.OrdinalIgnoreCase);
        public IReadOnlyCollection<string> Permissions => Array.Empty<string>();
    }

    private sealed class StubUserRepository(int activeAdminCount, IReadOnlyList<string> targetRoles) : IUserRepository
    {
        public Task<PagedResult<UserDto>> GetPagedAsync(QueryOptions<UserDto>? options = null, int page = 1, int pageSize = 20, CancellationToken cancellationToken = default)
            => Task.FromResult(new PagedResult<UserDto>(Array.Empty<UserDto>(), 0, page, pageSize));
        public Task<UserDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
            => Task.FromResult<UserDto?>(new UserDto { Id = id, Email = "admin@erpco.com" });
        public Task<int> CreateAsync(string firstName, string lastName, string email, string password, int roleId, CancellationToken cancellationToken = default)
            => Task.FromResult(1);
        public Task<bool> UpdateProfileAsync(int id, string firstName, string lastName, string email, CancellationToken cancellationToken = default)
            => Task.FromResult(true);
        public Task<bool> ChangeRoleAsync(int id, int roleId, CancellationToken cancellationToken = default)
            => Task.FromResult(true);
        public Task<bool> SoftDeleteAsync(int id, CancellationToken cancellationToken = default)
            => Task.FromResult(true);
        public Task<IReadOnlyList<string>> GetRoleNamesAsync(int userId, CancellationToken cancellationToken = default)
            => Task.FromResult(targetRoles);
        public Task<int> CountActiveUsersInRoleAsync(string roleName, CancellationToken cancellationToken = default)
            => Task.FromResult(activeAdminCount);
        public Task<IReadOnlyList<int>> GetActiveUserIdsInRoleAsync(int roleId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<int>>(Array.Empty<int>());
    }

    private sealed class StubRoleRepository(params RoleDto[] roles) : IRoleRepository
    {
        public Task<PagedResult<RoleDto>> GetPagedAsync(QueryOptions<RoleDto>? options = null, int page = 1, int pageSize = 20, CancellationToken cancellationToken = default)
            => Task.FromResult(new PagedResult<RoleDto>(roles, roles.Length, page, pageSize));
        public Task<RoleDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
            => Task.FromResult(roles.FirstOrDefault(r => r.Id == id));
        public Task<int> CreateAsync(string name, string permissions, CancellationToken cancellationToken = default)
            => Task.FromResult(1);
        public Task<bool> UpdateAsync(int id, string name, string permissions, CancellationToken cancellationToken = default)
            => Task.FromResult(true);
        public Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default)
            => Task.FromResult(true);
    }

    private sealed class StubRefreshTokenRepository : IRefreshTokenRepository
    {
        public Task<RefreshToken?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken) => Task.FromResult<RefreshToken?>(null);
        public Task AddAsync(RefreshToken refreshToken, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task RevokeAllForUsersAsync(IEnumerable<int> userIds, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task RevokeFamilyAsync(Guid tokenFamilyId, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class StubUnitOfWork : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(0);
    }
}
