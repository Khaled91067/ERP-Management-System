namespace ERP.Domain.Webhooks;

public enum WebhookDeliveryStatus
{
    Pending = 0,
    Delivered = 1,
    Retrying = 2,
    Failed = 3
}
