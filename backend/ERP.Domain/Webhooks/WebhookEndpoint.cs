namespace ERP.Domain.Webhooks;

using System.Text.Json;

public class WebhookEndpoint : SoftDeletableEntity
{
    public const int DefaultMaxConsecutiveFailures = 10;

    public string Url { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public string EventTypesJson { get; private set; } = "[]";
    public string EncryptedSecret { get; private set; } = string.Empty;
    public bool IsEnabled { get; private set; } = true;
    public int ConsecutiveFailures { get; private set; }
    public string? DisabledReason { get; private set; }
    public int? CreatedByUserId { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    private readonly List<WebhookDelivery> _deliveries = [];
    public IReadOnlyCollection<WebhookDelivery> Deliveries => _deliveries.AsReadOnly();

    private WebhookEndpoint() { }

    public static WebhookEndpoint Create(
        string url,
        IEnumerable<string> eventTypes,
        string encryptedSecret,
        string? description = null,
        int? createdByUserId = null,
        bool isEnabled = true)
    {
        if (string.IsNullOrWhiteSpace(encryptedSecret))
            throw new BusinessRuleValidationException("Webhook signing secret is required.");

        var endpoint = new WebhookEndpoint
        {
            EncryptedSecret = encryptedSecret.Trim(),
            CreatedByUserId = createdByUserId
        };

        endpoint.ValidateAndAssign(url, eventTypes, description, isEnabled);
        return endpoint;
    }

    public void Update(
        string url,
        IEnumerable<string> eventTypes,
        string? description,
        bool isEnabled)
    {
        ValidateAndAssign(url, eventTypes, description, isEnabled);
        if (isEnabled)
        {
            DisabledReason = null;
            ConsecutiveFailures = 0;
        }
    }

    public void RotateSecret(string newEncryptedSecret)
    {
        if (string.IsNullOrWhiteSpace(newEncryptedSecret))
            throw new BusinessRuleValidationException("Webhook signing secret is required.");

        EncryptedSecret = newEncryptedSecret.Trim();
    }

    public void Disable(string? reason = null)
    {
        IsEnabled = false;
        DisabledReason = string.IsNullOrWhiteSpace(reason) ? null : Truncate(reason.Trim(), 500);
    }

    public void RecordDeliverySuccess()
    {
        ConsecutiveFailures = 0;
    }

    public bool RecordDeliveryFailure(int maxConsecutiveFailures = DefaultMaxConsecutiveFailures)
    {
        if (maxConsecutiveFailures <= 0)
            throw new BusinessRuleValidationException("Max consecutive failures must be positive.");

        ConsecutiveFailures++;
        if (IsEnabled && ConsecutiveFailures >= maxConsecutiveFailures)
        {
            IsEnabled = false;
            DisabledReason = $"Auto-disabled after {ConsecutiveFailures} consecutive delivery failures.";
            return true;
        }

        return false;
    }

    public IReadOnlyList<string> GetEventTypes()
    {
        if (string.IsNullOrWhiteSpace(EventTypesJson))
            return [];

        try
        {
            return JsonSerializer.Deserialize<List<string>>(EventTypesJson) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    public bool SubscribesTo(string eventType)
    {
        if (string.IsNullOrWhiteSpace(eventType))
            return false;

        return GetEventTypes().Contains(eventType.Trim(), StringComparer.OrdinalIgnoreCase);
    }

    private void ValidateAndAssign(
        string url,
        IEnumerable<string> eventTypes,
        string? description,
        bool isEnabled)
    {
        if (string.IsNullOrWhiteSpace(url))
            throw new BusinessRuleValidationException("Webhook URL is required.");

        var trimmedUrl = url.Trim();
        if (trimmedUrl.Length > 2048)
            throw new BusinessRuleValidationException("Webhook URL cannot exceed 2048 characters.");

        var normalizedEvents = (eventTypes ?? [])
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Select(WebhookEventTypes.Normalize)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (normalizedEvents.Count == 0)
            throw new BusinessRuleValidationException("At least one subscribable webhook event type is required.");

        foreach (var evt in normalizedEvents)
        {
            if (!WebhookEventTypes.IsValidSubscribable(evt))
                throw new BusinessRuleValidationException($"Unsupported webhook event type '{evt}'.");
        }

        var trimmedDescription = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (trimmedDescription is not null && trimmedDescription.Length > 500)
            throw new BusinessRuleValidationException("Webhook description cannot exceed 500 characters.");

        Url = trimmedUrl;
        EventTypesJson = JsonSerializer.Serialize(normalizedEvents);
        Description = trimmedDescription;
        IsEnabled = isEnabled;
    }

    private static string Truncate(string value, int maxLength)
        => value.Length <= maxLength ? value : value[..maxLength];
}
