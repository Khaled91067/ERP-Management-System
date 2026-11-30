namespace ERP.Infrastructure.Webhooks;

using System.Text.Json;

using ERP.Application.Abstractions.Webhooks;
using ERP.Domain.Webhooks;

public sealed class WebhookEventPublisher : IWebhookEventPublisher
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    private readonly IWebhookRepository _webhookRepository;

    public WebhookEventPublisher(IWebhookRepository webhookRepository)
    {
        _webhookRepository = webhookRepository;
    }

    public async Task EnqueueAsync(
        string eventType,
        object payload,
        CancellationToken cancellationToken = default)
    {
        var endpoints = await _webhookRepository.GetActiveEndpointsForEventAsync(eventType, cancellationToken);
        if (endpoints.Count == 0)
            return;

        var utcNow = DateTime.UtcNow;

        foreach (var endpoint in endpoints)
        {
            var eventId = $"evt_{Guid.NewGuid():N}";
            var envelope = new
            {
                id = eventId,
                @event = eventType,
                timestamp = utcNow.ToString("O"),
                data = payload,
            };

            var payloadJson = JsonSerializer.Serialize(envelope, SerializerOptions);
            var delivery = WebhookDelivery.Create(endpoint.Id, eventId, eventType, payloadJson, utcNow);
            _webhookRepository.AddDelivery(delivery);
        }
    }
}
