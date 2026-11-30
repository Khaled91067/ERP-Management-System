namespace ERP.Application.Abstractions.Webhooks;

public interface IWebhookSecretProtector
{
    string GenerateSecret();
    string Protect(string plaintextSecret);
    string Unprotect(string encryptedSecret);
}

public sealed record WebhookUrlValidationResult(bool IsValid, string? ErrorMessage = null)
{
    public static WebhookUrlValidationResult Success() => new(true);
    public static WebhookUrlValidationResult Failure(string errorMessage) => new(false, errorMessage);
}

public interface IWebhookUrlValidator
{
    Task<WebhookUrlValidationResult> ValidateAsync(string url, CancellationToken cancellationToken = default);
}

public sealed record WebhookSignature(long Timestamp, string SignatureHeader);

public interface IWebhookSigner
{
    WebhookSignature Sign(string plaintextSecret, string payloadJson, long unixTimestamp);
}

public interface IWebhookEventPublisher
{
    Task EnqueueAsync(string eventType, object payload, CancellationToken cancellationToken = default);
}
