namespace ERP.Infrastructure.Webhooks;

using System.Security.Cryptography;
using System.Text;

using ERP.Application.Abstractions.Webhooks;

public sealed class HmacWebhookSigner : IWebhookSigner
{
    public WebhookSignature Sign(string plaintextSecret, string payloadJson, long unixTimestamp)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(plaintextSecret);
        ArgumentNullException.ThrowIfNull(payloadJson);

        var keyBytes = Encoding.UTF8.GetBytes(plaintextSecret);
        var messageBytes = Encoding.UTF8.GetBytes($"{unixTimestamp}.{payloadJson}");

        var hashBytes = HMACSHA256.HashData(keyBytes, messageBytes);
        var signatureHex = Convert.ToHexStringLower(hashBytes);

        return new WebhookSignature(unixTimestamp, $"t={unixTimestamp},v1={signatureHex}");
    }
}
