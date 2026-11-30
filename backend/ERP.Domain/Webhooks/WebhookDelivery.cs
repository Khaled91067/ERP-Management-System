namespace ERP.Domain.Webhooks;

public class WebhookDelivery : BaseEntity
{
    public const int DefaultMaxAttempts = 5;
    public const int MaxErrorLength = 1000;

    private static readonly TimeSpan[] BackoffSchedule =
    [
        TimeSpan.FromMinutes(1),
        TimeSpan.FromMinutes(5),
        TimeSpan.FromMinutes(15),
        TimeSpan.FromHours(1),
        TimeSpan.FromHours(6)
    ];

    public int WebhookEndpointId { get; private set; }
    public WebhookEndpoint? WebhookEndpoint { get; private set; }
    public string EventId { get; private set; } = string.Empty;
    public string EventType { get; private set; } = string.Empty;
    public string PayloadJson { get; private set; } = "{}";
    public WebhookDeliveryStatus Status { get; private set; }
    public int AttemptCount { get; private set; }
    public int MaxAttempts { get; private set; } = DefaultMaxAttempts;
    public DateTime? NextAttemptAt { get; private set; }
    public int? LastResponseCode { get; private set; }
    public string? LastError { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? CompletedAt { get; private set; }

    private WebhookDelivery() { }

    public static WebhookDelivery Create(
        int endpointId,
        string eventId,
        string eventType,
        string payloadJson,
        DateTime utcNow,
        int maxAttempts = DefaultMaxAttempts)
    {
        if (endpointId <= 0)
            throw new BusinessRuleValidationException("Webhook endpoint ID must be valid.");

        if (string.IsNullOrWhiteSpace(eventId))
            throw new BusinessRuleValidationException("Webhook event ID is required.");

        if (string.IsNullOrWhiteSpace(eventType))
            throw new BusinessRuleValidationException("Webhook event type is required.");

        if (string.IsNullOrWhiteSpace(payloadJson))
            throw new BusinessRuleValidationException("Webhook payload JSON is required.");

        if (maxAttempts <= 0)
            throw new BusinessRuleValidationException("Max attempts must be positive.");

        return new WebhookDelivery
        {
            WebhookEndpointId = endpointId,
            EventId = eventId.Trim(),
            EventType = eventType.Trim(),
            PayloadJson = payloadJson,
            Status = WebhookDeliveryStatus.Pending,
            AttemptCount = 0,
            MaxAttempts = maxAttempts,
            NextAttemptAt = utcNow,
            CreatedAt = utcNow
        };
    }

    public void MarkDelivered(int statusCode, DateTime utcNow)
    {
        AttemptCount++;
        Status = WebhookDeliveryStatus.Delivered;
        LastResponseCode = statusCode;
        LastError = null;
        NextAttemptAt = null;
        CompletedAt = utcNow;
    }

    public void MarkAttemptFailed(int? statusCode, string? error, DateTime utcNow)
    {
        AttemptCount++;
        LastResponseCode = statusCode;
        LastError = string.IsNullOrWhiteSpace(error)
            ? null
            : (error.Trim().Length <= MaxErrorLength ? error.Trim() : error.Trim()[..MaxErrorLength]);

        if (AttemptCount >= MaxAttempts)
        {
            Status = WebhookDeliveryStatus.Failed;
            NextAttemptAt = null;
            CompletedAt = utcNow;
            return;
        }

        Status = WebhookDeliveryStatus.Retrying;
        var backoffIndex = Math.Min(AttemptCount - 1, BackoffSchedule.Length - 1);
        NextAttemptAt = utcNow.Add(BackoffSchedule[backoffIndex]);
        CompletedAt = null;
    }

    public void ScheduleManualRetry(DateTime utcNow)
    {
        if (Status is not (WebhookDeliveryStatus.Failed or WebhookDeliveryStatus.Retrying))
            throw new BusinessRuleValidationException("Only failed or retrying deliveries can be manually retried.");

        if (AttemptCount >= MaxAttempts)
        {
            MaxAttempts = AttemptCount + 1;
        }

        Status = WebhookDeliveryStatus.Pending;
        NextAttemptAt = utcNow;
        CompletedAt = null;
    }
}
