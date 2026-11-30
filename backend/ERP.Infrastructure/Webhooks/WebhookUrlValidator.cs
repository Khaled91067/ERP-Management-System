namespace ERP.Infrastructure.Webhooks;

using System.Net;
using System.Net.Sockets;

using ERP.Application.Abstractions.Webhooks;

using Microsoft.Extensions.Hosting;

public sealed class WebhookUrlValidator : IWebhookUrlValidator
{
    private readonly IHostEnvironment _environment;

    public WebhookUrlValidator(IHostEnvironment environment)
    {
        _environment = environment;
    }

    public async Task<WebhookUrlValidationResult> ValidateAsync(
        string url,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(url))
            return WebhookUrlValidationResult.Failure("Webhook URL is required.");

        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
            return WebhookUrlValidationResult.Failure("Webhook URL must be a valid absolute URI.");

        if (!string.IsNullOrEmpty(uri.UserInfo))
            return WebhookUrlValidationResult.Failure("Webhook URL must not contain embedded credentials.");

        var isHttps = string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
        var isHttp = string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase);

        if (!isHttps && !isHttp)
            return WebhookUrlValidationResult.Failure("Webhook URL must use HTTP or HTTPS.");

        if (_environment.IsProduction() && !isHttps)
            return WebhookUrlValidationResult.Failure("Webhook URL must use HTTPS in production.");

        var host = uri.DnsSafeHost.Trim().TrimEnd('.').ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(host))
            return WebhookUrlValidationResult.Failure("Webhook URL must include a valid host.");

        if (IsBlockedHostname(host))
            return WebhookUrlValidationResult.Failure("Webhook URL host is not allowed.");

        if (IPAddress.TryParse(host, out var literalIp))
        {
            return IsBlockedIpAddress(literalIp)
                ? WebhookUrlValidationResult.Failure("Webhook URL cannot target private, loopback, or link-local IP addresses.")
                : WebhookUrlValidationResult.Success();
        }

        IPAddress[] addresses;
        try
        {
            addresses = await Dns.GetHostAddressesAsync(host, cancellationToken);
        }
        catch (SocketException)
        {
            return WebhookUrlValidationResult.Failure("Webhook URL host could not be resolved.");
        }

        if (addresses.Length == 0)
            return WebhookUrlValidationResult.Failure("Webhook URL host did not resolve to any IP address.");

        foreach (var address in addresses)
        {
            if (IsBlockedIpAddress(address))
            {
                return WebhookUrlValidationResult.Failure(
                    "Webhook URL resolves to a private, loopback, or link-local IP address.");
            }
        }

        return WebhookUrlValidationResult.Success();
    }

    private static bool IsBlockedHostname(string host)
    {
        return host == "localhost"
            || host.EndsWith(".localhost", StringComparison.Ordinal)
            || host.EndsWith(".local", StringComparison.Ordinal)
            || host.EndsWith(".internal", StringComparison.Ordinal);
    }

    internal static bool IsBlockedIpAddress(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (IPAddress.IsLoopback(address)
            || address.Equals(IPAddress.Any)
            || address.Equals(IPAddress.IPv6Any)
            || address.Equals(IPAddress.None)
            || address.Equals(IPAddress.IPv6None))
        {
            return true;
        }

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var bytes = address.GetAddressBytes();
            return bytes[0] == 0 // 0.0.0.0/8
                || bytes[0] == 10 // 10.0.0.0/8
                || bytes[0] == 127 // 127.0.0.0/8
                || (bytes[0] == 169 && bytes[1] == 254) // 169.254.0.0/16 link-local / cloud metadata
                || (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) // 172.16.0.0/12
                || (bytes[0] == 192 && bytes[1] == 168) // 192.168.0.0/16
                || (bytes[0] == 100 && bytes[1] >= 64 && bytes[1] <= 127) // 100.64.0.0/10 CGNAT
                || bytes[0] >= 224; // multicast / reserved
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6Multicast)
                return true;

            var bytes = address.GetAddressBytes();
            // fc00::/7 Unique Local Addresses
            if ((bytes[0] & 0xFE) == 0xFC)
                return true;

            // fe80::/10 Link-Local
            if (bytes[0] == 0xFE && (bytes[1] & 0xC0) == 0x80)
                return true;
        }

        return false;
    }
}
