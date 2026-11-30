namespace ERP.Domain.Webhooks;

public static class WebhookEventTypes
{
    public const string OrderCreated = "order.created";
    public const string InvoicePaid = "invoice.paid";
    public const string InventoryLowStock = "inventory.low_stock";
    public const string PurchaseOrderReceived = "purchase_order.received";
    public const string WebhookTest = "webhook.test";

    public static readonly IReadOnlyList<string> SubscribableEvents =
    [
        OrderCreated,
        InvoicePaid,
        InventoryLowStock,
        PurchaseOrderReceived
    ];

    public static bool IsValidSubscribable(string? eventType)
    {
        if (string.IsNullOrWhiteSpace(eventType))
            return false;

        var trimmed = eventType.Trim();
        return SubscribableEvents.Contains(trimmed, StringComparer.OrdinalIgnoreCase);
    }

    public static string Normalize(string eventType)
    {
        var trimmed = (eventType ?? string.Empty).Trim();
        var match = SubscribableEvents.FirstOrDefault(
            e => e.Equals(trimmed, StringComparison.OrdinalIgnoreCase));

        return match ?? trimmed.ToLowerInvariant();
    }
}
