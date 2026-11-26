using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Tasks;

using ERP.Api.Controllers;
using ERP.Application.Abstractions.Authentication;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Exceptions;
using ERP.Application.Features.Authentication.DTOs;
using ERP.Application.Features.Identity.DTOs;
using ERP.Domain.Identity.Permissions;
using ERP.Infrastructure.Identity;
using ERP.Infrastructure.Persistence;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using Xunit;

namespace ERP.Api.Tests;

public sealed class JwtWebApplicationFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:RedisConnection"] = ""
            });
        });
    }
}

public sealed class IdentityAuthIntegrationTests : IClassFixture<JwtWebApplicationFactory>
{
    private readonly JwtWebApplicationFactory _factory;

    public IdentityAuthIntegrationTests(JwtWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task SeededAdmin_CanLogin_AccessProtectedEndpoints_AndRotateRefreshToken()
    {
        using var client = _factory.CreateClient();

        // 1. Login with seeded admin credentials using ASP.NET Core Identity
        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new
        {
            Email = "admin@erpco.com",
            Password = "Admin123456"
        });
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var (auth, initialRefreshToken, loginRawJson) = await AuthCookieTestHelper.ReadAuthResponseAsync(loginResponse);
        Assert.DoesNotContain("refreshToken", loginRawJson, StringComparison.OrdinalIgnoreCase);
        Assert.NotNull(auth.User);
        Assert.Contains("Administrator", auth.User.Roles);
        Assert.NotEmpty(auth.User.Permissions);

        // 2. Real JWT grants access to protected Admin endpoints
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        var usersResponse = await client.GetAsync("/api/admin/users");
        Assert.Equal(HttpStatusCode.OK, usersResponse.StatusCode);

        // 3. Refresh rotates token pair via HttpOnly cookie
        var refreshResponse = await client.PostAsJsonAsync("/api/auth/refresh", new { });
        Assert.Equal(HttpStatusCode.OK, refreshResponse.StatusCode);

        var (rotatedAuth, rotatedRefreshToken, rotatedRawJson) = await AuthCookieTestHelper.ReadAuthResponseAsync(refreshResponse);
        Assert.DoesNotContain("refreshToken", rotatedRawJson, StringComparison.OrdinalIgnoreCase);
        Assert.NotNull(rotatedAuth.User);
        Assert.NotEqual(initialRefreshToken, rotatedRefreshToken);

        // 4. Replaying revoked refresh token fails with 401
        using var replayClient = _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        replayClient.DefaultRequestHeaders.Add("Cookie", $"{AuthController.RefreshTokenCookieName}={Uri.EscapeDataString(initialRefreshToken)}");
        var replayResponse = await replayClient.PostAsync("/api/auth/refresh", null);
        Assert.Equal(HttpStatusCode.Unauthorized, replayResponse.StatusCode);
    }

    [Fact]
    public async Task UserLifecycle_RoleChangeRevokesTokens_AndSoftDeleteBlocksLogin()
    {
        using var adminClient = _factory.CreateClient();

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

        var salesRole = Assert.Single(roles, r => r.Name == "Sales");
        var warehouseRole = Assert.Single(roles, r => r.Name == "Warehouse");

        var tempEmail = $"identity-test-{Guid.NewGuid():N}@erpco.com";
        var createUserResponse = await adminClient.PostAsJsonAsync("/api/admin/users", new
        {
            FirstName = "Identity",
            LastName = "Tester",
            Email = tempEmail,
            Password = "TempUser123",
            RoleId = salesRole.Id
        });
        Assert.Equal(HttpStatusCode.Created, createUserResponse.StatusCode);
        var createdPayload = await createUserResponse.Content.ReadFromJsonAsync<JsonElement>();
        var createdUserId = createdPayload.GetProperty("id").GetInt32();

        using var userClient = _factory.CreateClient();
        var userLogin = await userClient.PostAsJsonAsync("/api/auth/login", new
        {
            Email = tempEmail,
            Password = "TempUser123"
        });
        Assert.Equal(HttpStatusCode.OK, userLogin.StatusCode);
        var (userAuth, _, _) = await AuthCookieTestHelper.ReadAuthResponseAsync(userLogin);

        userClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", userAuth.AccessToken);
        var ordersGet = await userClient.GetAsync("/api/orders");
        Assert.Equal(HttpStatusCode.OK, ordersGet.StatusCode);

        var changeRoleResponse = await adminClient.PatchAsJsonAsync($"/api/admin/users/{createdUserId}/role", new
        {
            RoleId = warehouseRole.Id
        });
        Assert.Equal(HttpStatusCode.NoContent, changeRoleResponse.StatusCode);

        var revokedRefresh = await userClient.PostAsync("/api/auth/refresh", null);
        Assert.Equal(HttpStatusCode.Unauthorized, revokedRefresh.StatusCode);

        var deleteResponse = await adminClient.DeleteAsync($"/api/admin/users/{createdUserId}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var deletedLogin = await userClient.PostAsJsonAsync("/api/auth/login", new
        {
            Email = tempEmail,
            Password = "TempUser123"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, deletedLogin.StatusCode);

        var deletedGet = await adminClient.GetAsync($"/api/admin/users/{createdUserId}");
        Assert.Equal(HttpStatusCode.NotFound, deletedGet.StatusCode);
    }

    [Fact]
    public async Task AdminQueries_ValidationAndConflictMapping_AndSoftDeleteEmailReuse()
    {
        using var adminClient = _factory.CreateClient();

        var adminLogin = await adminClient.PostAsJsonAsync("/api/auth/login", new
        {
            Email = "admin@erpco.com",
            Password = "Admin123456"
        });
        Assert.Equal(HttpStatusCode.OK, adminLogin.StatusCode);
        var (adminAuth, _, _) = await AuthCookieTestHelper.ReadAuthResponseAsync(adminLogin);

        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);

        // 1. Verify QueryOptions<RoleDto> and QueryOptions<UserDto> SQL translation with search filtering
        var rolesSearchJson = await adminClient.GetFromJsonAsync<JsonElement>("/api/admin/roles?search=Sales&page=1&pageSize=10");
        var matchedRoles = rolesSearchJson.GetProperty("items").Deserialize<List<RoleDto>>(
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        Assert.NotNull(matchedRoles);
        var salesRole = Assert.Single(matchedRoles, r => r.Name == "Sales");

        var usersSearchJson = await adminClient.GetFromJsonAsync<JsonElement>("/api/admin/users?search=admin@erpco.com&page=1&pageSize=10");
        var matchedUsers = usersSearchJson.GetProperty("items").Deserialize<List<UserDto>>(
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        Assert.NotNull(matchedUsers);
        Assert.Contains(matchedUsers, u => u.Email == "admin@erpco.com");

        // 2. Weak password maps to 400 Bad Request with Password field validation error
        var reusableEmail = $"reuse-test-{Guid.NewGuid():N}@erpco.com";
        var weakPwdResponse = await adminClient.PostAsJsonAsync("/api/admin/users", new
        {
            FirstName = "Weak",
            LastName = "Password",
            Email = reusableEmail,
            Password = "weak",
            RoleId = salesRole.Id
        });
        Assert.Equal(HttpStatusCode.BadRequest, weakPwdResponse.StatusCode);
        var problemJson = await weakPwdResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problemJson.TryGetProperty("errors", out var errorsElement));
        Assert.True(errorsElement.TryGetProperty("Password", out _));

        // 3. Create valid user -> verify duplicate email returns 409 Conflict
        var createFirstResponse = await adminClient.PostAsJsonAsync("/api/admin/users", new
        {
            FirstName = "Reuse",
            LastName = "First",
            Email = reusableEmail,
            Password = "ValidUser123",
            RoleId = salesRole.Id
        });
        Assert.Equal(HttpStatusCode.Created, createFirstResponse.StatusCode);
        var firstUserId = (await createFirstResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        var duplicateResponse = await adminClient.PostAsJsonAsync("/api/admin/users", new
        {
            FirstName = "Duplicate",
            LastName = "User",
            Email = reusableEmail,
            Password = "ValidUser123",
            RoleId = salesRole.Id
        });
        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);

        DateTimeOffset? beforeDeleteModifiedAt;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var createdUser = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == firstUserId);
            Assert.NotNull(createdUser);
            beforeDeleteModifiedAt = createdUser.LastModifiedAt;
        }

        // 4. Soft-delete user -> verify AppDbContext auditing sets DeletedAt without changing LastModifiedAt, and reuse same email
        var deleteResponse = await adminClient.DeleteAsync($"/api/admin/users/{firstUserId}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var softDeletedUser = await db.Users.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Id == firstUserId);
            Assert.NotNull(softDeletedUser);
            Assert.True(softDeletedUser.IsDeleted);
            Assert.False(softDeletedUser.IsActive);
            Assert.NotNull(softDeletedUser.DeletedAt);
            Assert.Equal(beforeDeleteModifiedAt, softDeletedUser.LastModifiedAt);
        }

        var createReusedResponse = await adminClient.PostAsJsonAsync("/api/admin/users", new
        {
            FirstName = "Reuse",
            LastName = "Second",
            Email = reusableEmail,
            Password = "ValidUser123",
            RoleId = salesRole.Id
        });
        Assert.Equal(HttpStatusCode.Created, createReusedResponse.StatusCode);
        var secondUserId = (await createReusedResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        await adminClient.DeleteAsync($"/api/admin/users/{secondUserId}");
    }

    [Fact]
    public async Task AuthenticateAsync_LocksOutUserAfterFiveFailedAttempts()
    {
        using var scope = _factory.Services.CreateScope();
        var authService = scope.ServiceProvider.GetRequiredService<IIdentityAuthService>();
        var userRepository = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        var roleRepository = scope.ServiceProvider.GetRequiredService<IRoleRepository>();

        var roleOptions = new QueryOptions<RoleDto>
        {
            AsNoTracking = true,
            OrderBy = q => q.OrderBy(r => r.Name)
        };
        roleOptions.Filters.Add(r => r.Name == "Sales");

        var roles = await roleRepository.GetPagedAsync(roleOptions, 1, 10);
        var salesRole = Assert.Single(roles.Items);

        var lockoutEmail = $"lockout-test-{Guid.NewGuid():N}@erpco.com";
        var userId = await userRepository.CreateAsync("Lockout", "Tester", lockoutEmail, "ValidPass123", salesRole.Id);

        try
        {
            for (var i = 0; i < 5; i++)
            {
                await Assert.ThrowsAsync<UnauthorizedException>(() =>
                    authService.AuthenticateAsync(lockoutEmail, "WrongPassword999"));
            }

            var ex = await Assert.ThrowsAsync<UnauthorizedException>(() =>
                authService.AuthenticateAsync(lockoutEmail, "ValidPass123"));
            Assert.Contains("locked", ex.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            await userRepository.SoftDeleteAsync(userId);
        }
    }

    [Fact]
    public async Task TokenService_MultiRoleUser_UnionsPermissionsFromAllRoles()
    {
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var userRepository = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        var tokenService = scope.ServiceProvider.GetRequiredService<ITokenService>();

        var multiRoleEmail = $"multirole-{Guid.NewGuid():N}@erpco.com";
        var user = new ApplicationUser
        {
            UserName = multiRoleEmail,
            Email = multiRoleEmail,
            FirstName = "Multi",
            LastName = "Role",
            EmailConfirmed = true,
            IsActive = true
        };

        var createResult = await userManager.CreateAsync(user, "MultiRole123");
        Assert.True(createResult.Succeeded);

        try
        {
            var addRolesResult = await userManager.AddToRolesAsync(user, ["Sales", "Warehouse"]);
            Assert.True(addRolesResult.Succeeded);

            var jwt = await tokenService.GenerateTokenAsync(user.Id);
            var parsed = new JwtSecurityTokenHandler().ReadJwtToken(jwt);

            var roleClaims = parsed.Claims
                .Where(c => c.Type == ClaimTypes.Role || c.Type == "role")
                .Select(c => c.Value)
                .ToHashSet();
            Assert.Contains("Sales", roleClaims);
            Assert.Contains("Warehouse", roleClaims);

            var permissionClaims = parsed.Claims
                .Where(c => c.Type == "permission")
                .Select(c => c.Value)
                .ToList();

            // Union across Sales (Orders.Write) and Warehouse (Products.AdjustStock) with no duplicates
            Assert.Contains(Permissions.Orders.Write, permissionClaims);
            Assert.Contains(Permissions.Products.AdjustStock, permissionClaims);
            Assert.Equal(permissionClaims.Distinct(StringComparer.OrdinalIgnoreCase).Count(), permissionClaims.Count);
        }
        finally
        {
            await userRepository.SoftDeleteAsync(user.Id);
        }
    }

    [Fact]
    public async Task RefreshToken_StoresSha256Hash_PreservesFamily_AndRevokesFamilyOnReplay()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "10.20.5.1");

        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new
        {
            Email = "finance@erpco.com",
            Password = "Password123!"
        });
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        var (_, initialRefreshToken, _) = await AuthCookieTestHelper.ReadAuthResponseAsync(loginResponse);

        Guid familyId;
        string initialHash;
        using (var scope = _factory.Services.CreateScope())
        {
            var tokenService = scope.ServiceProvider.GetRequiredService<ITokenService>();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            initialHash = tokenService.HashRefreshToken(initialRefreshToken);
            Assert.NotEqual(initialRefreshToken, initialHash);
            Assert.Equal(64, initialHash.Length);

            var storedInitial = await db.RefreshTokens.AsNoTracking()
                .FirstOrDefaultAsync(rt => rt.TokenHash == initialHash);
            Assert.NotNull(storedInitial);
            Assert.NotEqual(Guid.Empty, storedInitial.TokenFamilyId);
            familyId = storedInitial.TokenFamilyId;
        }

        // Rotate refresh token normally via HttpOnly cookie
        var refreshResponse = await client.PostAsync("/api/auth/refresh", null);
        Assert.Equal(HttpStatusCode.OK, refreshResponse.StatusCode);
        var (_, rotatedRefreshToken, _) = await AuthCookieTestHelper.ReadAuthResponseAsync(refreshResponse);

        using (var scope = _factory.Services.CreateScope())
        {
            var tokenService = scope.ServiceProvider.GetRequiredService<ITokenService>();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var rotatedHash = tokenService.HashRefreshToken(rotatedRefreshToken);
            var initialRow = await db.RefreshTokens.AsNoTracking().FirstAsync(rt => rt.TokenHash == initialHash);
            var rotatedRow = await db.RefreshTokens.AsNoTracking().FirstAsync(rt => rt.TokenHash == rotatedHash);

            Assert.NotNull(initialRow.RevokedAt);
            Assert.Equal(rotatedHash, initialRow.ReplacedByTokenHash);
            Assert.Equal(familyId, rotatedRow.TokenFamilyId);
            Assert.Null(rotatedRow.RevokedAt);
        }

        // Replay old revoked token via explicit Cookie header -> reuse detection revokes entire token family
        using var replayClient = _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        replayClient.DefaultRequestHeaders.Add("X-Forwarded-For", "10.20.5.2");
        replayClient.DefaultRequestHeaders.Add("Cookie", $"{AuthController.RefreshTokenCookieName}={Uri.EscapeDataString(initialRefreshToken)}");
        var replayResponse = await replayClient.PostAsync("/api/auth/refresh", null);
        Assert.Equal(HttpStatusCode.Unauthorized, replayResponse.StatusCode);

        // Legitimate active token in the same family must now be revoked too
        var legitimateAfterReplay = await client.PostAsync("/api/auth/refresh", null);
        Assert.Equal(HttpStatusCode.Unauthorized, legitimateAfterReplay.StatusCode);
    }
}
