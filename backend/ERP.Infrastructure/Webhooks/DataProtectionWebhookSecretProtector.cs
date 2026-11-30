namespace ERP.Infrastructure.Webhooks;

using System.Security.Cryptography;

using ERP.Application.Abstractions.Webhooks;

using Microsoft.AspNetCore.DataProtection;

public sealed class DataProtectionWebhookSecretProtector : IWebhookSecretProtector
{
    private const string ProtectorPurpose = "ERP.Webhooks.SigningSecret.v1";
    private readonly IDataProtector _protector;

    public DataProtectionWebhookSecretProtector(IDataProtectionProvider dataProtectionProvider)
    {
        _protector = dataProtectionProvider.CreateProtector(ProtectorPurpose);
    }

    public string GenerateSecret()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return $"whsec_{Convert.ToHexStringLower(bytes)}";
    }

    public string Protect(string plaintextSecret)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(plaintextSecret);
        return _protector.Protect(plaintextSecret);
    }

    public string Unprotect(string encryptedSecret)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(encryptedSecret);
        return _protector.Unprotect(encryptedSecret);
    }
}
