using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using ERP.Api.Controllers;
using ERP.Application.Abstractions.Communications;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ERP.Api.Tests;

public sealed class SpyEmailSender : IEmailSender
{
    public ConcurrentQueue<(string To, string Subject, string Body)> Messages { get; } = new();

    public Task SendAsync(string toEmail, string subject, string body, CancellationToken cancellationToken = default)
    {
        Messages.Enqueue((toEmail, subject, body));
        return Task.CompletedTask;
    }
}

public sealed class IntegrationTestWebApplicationFactory : WebApplicationFactory<Program>
{
    public SpyEmailSender EmailSpy { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:RedisConnection"] = ""
            });
        });

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(EmailSpy);
        });
    }
}

internal static class AuthCookieTestHelper
{
    public static async Task<HttpClient> CreateAuthenticatedClientAsync(
        WebApplicationFactory<Program> factory,
        string email = "admin@erpco.com",
        string password = "Admin123456",
        string? forwardedIp = null)
    {
        var client = factory.CreateClient();
        if (!string.IsNullOrWhiteSpace(forwardedIp))
        {
            client.DefaultRequestHeaders.Add("X-Forwarded-For", forwardedIp);
        }

        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new
        {
            Email = email,
            Password = password
        });
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var (auth, _, _) = await ReadAuthResponseAsync(loginResponse);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return client;
    }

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
