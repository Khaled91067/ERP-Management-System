using System;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;

using ERP.Api.Controllers;

namespace ERP.Api.Tests;

internal static class AuthCookieTestHelper
{
    public static async Task<(AuthResponse Body, string RefreshToken, string RawJson)> ReadAuthResponseAsync(HttpResponseMessage response)
    {
        var rawJson = await response.Content.ReadAsStringAsync();
        var body = JsonSerializer.Deserialize<AuthResponse>(rawJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        Assert.NotNull(body);
        Assert.False(string.IsNullOrWhiteSpace(body.AccessToken));

        var refreshToken = ExtractRefreshCookieValue(response);
        return (body, refreshToken, rawJson);
    }

    public static string ExtractRefreshCookieValue(HttpResponseMessage response)
    {
        Assert.True(response.Headers.TryGetValues("Set-Cookie", out var setCookies), "Expected Set-Cookie header.");
        var refreshCookieHeader = Assert.Single(setCookies, c => c.StartsWith($"{AuthController.RefreshTokenCookieName}=", StringComparison.Ordinal));

        Assert.Contains("httponly", refreshCookieHeader, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/api/auth", refreshCookieHeader, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", refreshCookieHeader, StringComparison.OrdinalIgnoreCase);

        var firstSegment = refreshCookieHeader.Split(';', 2)[0];
        var rawValue = firstSegment[(AuthController.RefreshTokenCookieName.Length + 1)..];
        return Uri.UnescapeDataString(rawValue);
    }

    public static void AssertRefreshCookieDeleted(HttpResponseMessage response)
    {
        Assert.True(response.Headers.TryGetValues("Set-Cookie", out var setCookies), "Expected Set-Cookie header to expire cookie.");
        var refreshCookieHeader = Assert.Single(setCookies, c => c.StartsWith($"{AuthController.RefreshTokenCookieName}=", StringComparison.Ordinal));
        Assert.Contains("expires=Thu, 01 Jan 1970", refreshCookieHeader, StringComparison.OrdinalIgnoreCase);
    }
}
