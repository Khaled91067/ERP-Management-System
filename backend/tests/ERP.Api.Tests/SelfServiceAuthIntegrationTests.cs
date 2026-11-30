using System.Net.Http.Headers;

using ERP.Application.Features.Authentication.DTOs;
using ERP.Application.Features.Identity.DTOs;
using ERP.Domain.Identity.Permissions;
using ERP.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace ERP.Api.Tests;

public sealed class SelfServiceAuthIntegrationTests : IClassFixture<IntegrationTestWebApplicationFactory>
{
    private readonly IntegrationTestWebApplicationFactory _factory;

    public SelfServiceAuthIntegrationTests(IntegrationTestWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private Task<HttpClient> CreateAdminClientAsync(string forwardedIp)
        => AuthCookieTestHelper.CreateAuthenticatedClientAsync(_factory, forwardedIp: forwardedIp);

    private static async Task<(int UserId, string Email)> CreateTempUserAsync(HttpClient adminClient, int roleId, string password)
    {
        var email = $"selfservice-{Guid.NewGuid():N}@erpco.com";
        var resp = await adminClient.PostAsJsonAsync("/api/admin/users", new
        {
            FirstName = "Self",
            LastName = "Service",
            Email = email,
            Password = password,
            RoleId = roleId
        });
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        var id = (await resp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        return (id, email);
    }

    private static async Task<List<RoleDto>> GetRolesAsync(HttpClient adminClient)
    {
        var rolesJson = await adminClient.GetFromJsonAsync<JsonElement>("/api/admin/roles?pageSize=50");
        var roles = rolesJson.GetProperty("items").Deserialize<List<RoleDto>>(
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        Assert.NotNull(roles);
        return roles;
    }

    [Fact]
    public async Task GetMe_RequiresAuth_AndReflectsLiveRoleChangesFromDatabase()
    {
        using var anonClient = _factory.CreateClient();
        var anonMe = await anonClient.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, anonMe.StatusCode);

        using var adminClient = await CreateAdminClientAsync("10.30.0.1");
        var roles = await GetRolesAsync(adminClient);
        var salesRole = Assert.Single(roles, r => r.Name == "Sales");
        var warehouseRole = Assert.Single(roles, r => r.Name == "Warehouse");

        var (userId, email) = await CreateTempUserAsync(adminClient, salesRole.Id, "InitialPass123");
        try
        {
            using var userClient = _factory.CreateClient();
            userClient.DefaultRequestHeaders.Add("X-Forwarded-For", "10.30.0.2");
            var loginResp = await userClient.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = "InitialPass123" });
            Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
            var (userAuth, _, _) = await AuthCookieTestHelper.ReadAuthResponseAsync(loginResp);

            userClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", userAuth.AccessToken);
            var meInitial = await userClient.GetFromJsonAsync<CurrentUserProfileDto>("/api/auth/me");
            Assert.NotNull(meInitial);
            Assert.Equal(userId, meInitial.Id);
            Assert.Equal("Self Service", meInitial.FullName);
            Assert.Contains("Sales", meInitial.Roles);
            Assert.Contains(Permissions.Orders.Write, meInitial.Permissions);

            // Admin changes user's role -> old JWT is immediately revoked via SecurityStamp validation
            var rolePatch = await adminClient.PatchAsJsonAsync($"/api/admin/users/{userId}/role", new { RoleId = warehouseRole.Id });
            Assert.Equal(HttpStatusCode.NoContent, rolePatch.StatusCode);

            var staleMeResp = await userClient.GetAsync("/api/auth/me");
            Assert.Equal(HttpStatusCode.Unauthorized, staleMeResp.StatusCode);

            // Re-authenticating issues a token with updated SecurityStamp and GET /api/auth/me reflects Warehouse permissions
            var reloginResp = await userClient.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = "InitialPass123" });
            Assert.Equal(HttpStatusCode.OK, reloginResp.StatusCode);
            var (reloginAuth, _, _) = await AuthCookieTestHelper.ReadAuthResponseAsync(reloginResp);
            userClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", reloginAuth.AccessToken);

            var meUpdated = await userClient.GetFromJsonAsync<CurrentUserProfileDto>("/api/auth/me");
            Assert.NotNull(meUpdated);
            Assert.Contains("Warehouse", meUpdated.Roles);
            Assert.DoesNotContain("Sales", meUpdated.Roles);
            Assert.Contains(Permissions.Products.AdjustStock, meUpdated.Permissions);
            Assert.DoesNotContain(Permissions.Orders.Write, meUpdated.Permissions);
        }
        finally
        {
            await adminClient.DeleteAsync($"/api/admin/users/{userId}");
        }
    }

    [Fact]
    public async Task ChangePassword_RejectsWrongCurrentPassword_AndValidChangeRevokesRefreshTokens()
    {
        using var adminClient = await CreateAdminClientAsync("10.30.1.1");
        var roles = await GetRolesAsync(adminClient);
        var salesRole = Assert.Single(roles, r => r.Name == "Sales");

        var (userId, email) = await CreateTempUserAsync(adminClient, salesRole.Id, "StartPass123");
        try
        {
            using var userClient = _factory.CreateClient();
            userClient.DefaultRequestHeaders.Add("X-Forwarded-For", "10.30.1.2");
            var loginResp = await userClient.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = "StartPass123" });
            Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
            var (initialAuth, initialRefreshToken, _) = await AuthCookieTestHelper.ReadAuthResponseAsync(loginResp);

            userClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", initialAuth.AccessToken);

            // Wrong current password -> 400 Bad Request
            var wrongResp = await userClient.PostAsJsonAsync("/api/auth/change-password", new
            {
                CurrentPassword = "WrongPassword123",
                NewPassword = "ChangedPass456"
            });
            Assert.Equal(HttpStatusCode.BadRequest, wrongResp.StatusCode);

            // Valid password change -> 204 NoContent and expires HttpOnly cookie
            var okResp = await userClient.PostAsJsonAsync("/api/auth/change-password", new
            {
                CurrentPassword = "StartPass123",
                NewPassword = "ChangedPass456"
            });
            Assert.Equal(HttpStatusCode.NoContent, okResp.StatusCode);
            AuthCookieTestHelper.AssertRefreshCookieDeleted(okResp);

            // Old refresh token was revoked server-side (even if replayed manually)
            var refreshAfterChange = await userClient.PostAsJsonAsync("/api/auth/refresh", new
            {
                RefreshToken = initialRefreshToken
            });
            Assert.Equal(HttpStatusCode.Unauthorized, refreshAfterChange.StatusCode);

            // Old password fails, new password succeeds
            var oldPwdLogin = await userClient.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = "StartPass123" });
            Assert.Equal(HttpStatusCode.Unauthorized, oldPwdLogin.StatusCode);

            var newPwdLogin = await userClient.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = "ChangedPass456" });
            Assert.Equal(HttpStatusCode.OK, newPwdLogin.StatusCode);
        }
        finally
        {
            await adminClient.DeleteAsync($"/api/admin/users/{userId}");
        }
    }

    [Fact]
    public async Task LogoutAll_RevokesAllSessionsRefreshTokens_AndRotatesSecurityStamp()
    {
        using var adminClient = await CreateAdminClientAsync("10.30.2.1");
        var roles = await GetRolesAsync(adminClient);
        var salesRole = Assert.Single(roles, r => r.Name == "Sales");

        var (userId, email) = await CreateTempUserAsync(adminClient, salesRole.Id, "SessionPass123");
        try
        {
            using var session1Client = _factory.CreateClient();
            session1Client.DefaultRequestHeaders.Add("X-Forwarded-For", "10.30.2.2");
            var login1 = await session1Client.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = "SessionPass123" });
            Assert.Equal(HttpStatusCode.OK, login1.StatusCode);
            var (auth1, refresh1Token, _) = await AuthCookieTestHelper.ReadAuthResponseAsync(login1);

            using var session2Client = _factory.CreateClient();
            session2Client.DefaultRequestHeaders.Add("X-Forwarded-For", "10.30.2.3");
            var login2 = await session2Client.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = "SessionPass123" });
            Assert.Equal(HttpStatusCode.OK, login2.StatusCode);
            await AuthCookieTestHelper.ReadAuthResponseAsync(login2);

            string? stampBefore;
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                stampBefore = await db.Users.AsNoTracking()
                    .Where(u => u.Id == userId)
                    .Select(u => u.SecurityStamp)
                    .FirstAsync();
            }

            session1Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth1.AccessToken);
            var logoutAllResp = await session1Client.PostAsync("/api/auth/logout-all", null);
            Assert.Equal(HttpStatusCode.NoContent, logoutAllResp.StatusCode);
            AuthCookieTestHelper.AssertRefreshCookieDeleted(logoutAllResp);

            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var stampAfter = await db.Users.AsNoTracking()
                    .Where(u => u.Id == userId)
                    .Select(u => u.SecurityStamp)
                    .FirstAsync();
                Assert.NotEqual(stampBefore, stampAfter);
            }

            var refresh1 = await session1Client.PostAsJsonAsync("/api/auth/refresh", new { RefreshToken = refresh1Token });
            var refresh2 = await session2Client.PostAsync("/api/auth/refresh", null);
            Assert.Equal(HttpStatusCode.Unauthorized, refresh1.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, refresh2.StatusCode);
        }
        finally
        {
            await adminClient.DeleteAsync($"/api/admin/users/{userId}");
        }
    }

    [Fact]
    public async Task ForgotAndResetPassword_PreventsEnumeration_RejectsInvalidToken_AndValidResetRevokesRefreshTokens()
    {
        using var adminClient = await CreateAdminClientAsync("10.30.3.1");
        var roles = await GetRolesAsync(adminClient);
        var salesRole = Assert.Single(roles, r => r.Name == "Sales");

        var (userId, email) = await CreateTempUserAsync(adminClient, salesRole.Id, "ResetBefore123");
        try
        {
            using var anonClient = _factory.CreateClient();
            anonClient.DefaultRequestHeaders.Add("X-Forwarded-For", "10.30.3.2");

            // Non-existent email returns identical generic 200 OK with no email dispatched
            var unknownResp = await anonClient.PostAsJsonAsync("/api/auth/forgot-password", new
            {
                Email = $"does-not-exist-{Guid.NewGuid():N}@erpco.com"
            });
            Assert.Equal(HttpStatusCode.OK, unknownResp.StatusCode);
            var unknownMsg = (await unknownResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("message").GetString();

            // User logs in first to obtain an active refresh token cookie
            using var userClient = _factory.CreateClient();
            userClient.DefaultRequestHeaders.Add("X-Forwarded-For", "10.30.3.3");
            var loginResp = await userClient.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = "ResetBefore123" });
            Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
            await AuthCookieTestHelper.ReadAuthResponseAsync(loginResp);

            // Existing email returns identical generic 200 OK and dispatches token
            var knownResp = await anonClient.PostAsJsonAsync("/api/auth/forgot-password", new { Email = email });
            Assert.Equal(HttpStatusCode.OK, knownResp.StatusCode);
            var knownMsg = (await knownResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("message").GetString();
            Assert.Equal(unknownMsg, knownMsg);

            var dispatched = Assert.Single(_factory.EmailSpy.Messages, m => m.To.Equals(email, StringComparison.OrdinalIgnoreCase));
            const string prefix = "Use the following token to reset your password: ";
            var resetToken = dispatched.Body.Replace(prefix, string.Empty, StringComparison.Ordinal);
            Assert.False(string.IsNullOrWhiteSpace(resetToken));

            // Invalid token is rejected cleanly with 400 Bad Request
            var badReset = await anonClient.PostAsJsonAsync("/api/auth/reset-password", new
            {
                Email = email,
                Token = "invalid-token-value",
                NewPassword = "ResetAfter456"
            });
            Assert.Equal(HttpStatusCode.BadRequest, badReset.StatusCode);

            // Valid reset succeeds -> clears cookie, revokes refresh tokens & updates password
            var validReset = await anonClient.PostAsJsonAsync("/api/auth/reset-password", new
            {
                Email = email,
                Token = resetToken,
                NewPassword = "ResetAfter456"
            });
            Assert.Equal(HttpStatusCode.NoContent, validReset.StatusCode);
            AuthCookieTestHelper.AssertRefreshCookieDeleted(validReset);

            var revokedRefresh = await userClient.PostAsync("/api/auth/refresh", null);
            Assert.Equal(HttpStatusCode.Unauthorized, revokedRefresh.StatusCode);

            var loginWithNewPassword = await userClient.PostAsJsonAsync("/api/auth/login", new
            {
                Email = email,
                Password = "ResetAfter456"
            });
            Assert.Equal(HttpStatusCode.OK, loginWithNewPassword.StatusCode);
        }
        finally
        {
            await adminClient.DeleteAsync($"/api/admin/users/{userId}");
        }
    }

    [Fact]
    public async Task ChangePassword_WithWeakNewPassword_IsRejectedByFluentValidation()
    {
        using var adminClient = await CreateAdminClientAsync("10.30.4.1");
        var roles = await GetRolesAsync(adminClient);
        var salesRole = Assert.Single(roles, r => r.Name == "Sales");

        var (userId, email) = await CreateTempUserAsync(adminClient, salesRole.Id, "ValidPass123");
        try
        {
            using var userClient = _factory.CreateClient();
            userClient.DefaultRequestHeaders.Add("X-Forwarded-For", "10.30.4.2");

            var loginResponse = await userClient.PostAsJsonAsync("/api/auth/login", new
            {
                Email = email,
                Password = "ValidPass123"
            });
            Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
            var (auth, _, _) = await AuthCookieTestHelper.ReadAuthResponseAsync(loginResponse);
            userClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);

            var badChangeResp = await userClient.PostAsJsonAsync("/api/auth/change-password", new
            {
                CurrentPassword = "ValidPass123",
                NewPassword = "weak"
            });

            Assert.Equal(HttpStatusCode.BadRequest, badChangeResp.StatusCode);
            var problem = await badChangeResp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("Validation Error", problem.GetProperty("title").GetString());
            Assert.True(problem.GetProperty("errors").TryGetProperty("NewPassword", out _));
        }
        finally
        {
            await adminClient.DeleteAsync($"/api/admin/users/{userId}");
        }
    }
}
