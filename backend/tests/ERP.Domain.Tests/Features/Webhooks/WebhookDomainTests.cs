namespace ERP.Domain.Tests.Features.Webhooks;

using ERP.Domain.Webhooks;

public sealed class WebhookDomainTests
{
    [Fact]
    public void WebhookDelivery_BackoffSchedule_ProgressesAndFailsAtMaxAttempts()
    {
        var t0 = new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
        var delivery = WebhookDelivery.Create(1, "evt_test001", WebhookEventTypes.OrderCreated, "{\"id\":1}", t0);

        delivery.Status.Should().Be(WebhookDeliveryStatus.Pending);
        delivery.AttemptCount.Should().Be(0);
        delivery.MaxAttempts.Should().Be(5);
        delivery.NextAttemptAt.Should().Be(t0);

        // Attempt 1 -> Retrying (+1m)
        delivery.MarkAttemptFailed(500, "Internal Server Error", t0);
        delivery.Status.Should().Be(WebhookDeliveryStatus.Retrying);
        delivery.AttemptCount.Should().Be(1);
        delivery.NextAttemptAt.Should().Be(t0.AddMinutes(1));

        // Attempt 2 -> Retrying (+5m)
        delivery.MarkAttemptFailed(502, "Bad Gateway", t0);
        delivery.Status.Should().Be(WebhookDeliveryStatus.Retrying);
        delivery.AttemptCount.Should().Be(2);
        delivery.NextAttemptAt.Should().Be(t0.AddMinutes(5));

        // Attempt 3 -> Retrying (+15m)
        delivery.MarkAttemptFailed(503, "Service Unavailable", t0);
        delivery.Status.Should().Be(WebhookDeliveryStatus.Retrying);
        delivery.AttemptCount.Should().Be(3);
        delivery.NextAttemptAt.Should().Be(t0.AddMinutes(15));

        // Attempt 4 -> Retrying (+1h)
        delivery.MarkAttemptFailed(504, "Gateway Timeout", t0);
        delivery.Status.Should().Be(WebhookDeliveryStatus.Retrying);
        delivery.AttemptCount.Should().Be(4);
        delivery.NextAttemptAt.Should().Be(t0.AddHours(1));

        // Attempt 5 -> Terminal Failed
        delivery.MarkAttemptFailed(500, new string('x', 1500), t0);
        delivery.Status.Should().Be(WebhookDeliveryStatus.Failed);
        delivery.AttemptCount.Should().Be(5);
        delivery.NextAttemptAt.Should().BeNull();
        delivery.CompletedAt.Should().Be(t0);
        delivery.LastError!.Length.Should().Be(WebhookDelivery.MaxErrorLength);

        // Manual retry extends MaxAttempts and re-queues as Pending
        var retryAt = t0.AddHours(2);
        delivery.ScheduleManualRetry(retryAt);
        delivery.Status.Should().Be(WebhookDeliveryStatus.Pending);
        delivery.MaxAttempts.Should().Be(6);
        delivery.NextAttemptAt.Should().Be(retryAt);
        delivery.CompletedAt.Should().BeNull();
    }

    [Fact]
    public void WebhookDelivery_ScheduleManualRetry_WhenDelivered_ThrowsBusinessRuleValidationException()
    {
        var now = DateTime.UtcNow;
        var delivery = WebhookDelivery.Create(1, "evt_ok", WebhookEventTypes.InvoicePaid, "{}", now);
        delivery.MarkDelivered(200, now);

        var act = () => delivery.ScheduleManualRetry(now);

        act.Should().Throw<BusinessRuleValidationException>();
    }

    [Fact]
    public void WebhookEndpoint_AutoDisablesAfterMaxConsecutiveFailures_AndResetsOnSuccess()
    {
        var endpoint = WebhookEndpoint.Create(
            "https://hooks.example.com/erp",
            [WebhookEventTypes.OrderCreated, WebhookEventTypes.InvoicePaid],
            "protected-secret");

        endpoint.IsEnabled.Should().BeTrue();
        endpoint.SubscribesTo(WebhookEventTypes.OrderCreated).Should().BeTrue();
        endpoint.SubscribesTo(WebhookEventTypes.InventoryLowStock).Should().BeFalse();

        // 3 failures then 1 success resets counter
        for (var i = 0; i < 3; i++)
        {
            endpoint.RecordDeliveryFailure(10).Should().BeFalse();
        }
        endpoint.ConsecutiveFailures.Should().Be(3);

        endpoint.RecordDeliverySuccess();
        endpoint.ConsecutiveFailures.Should().Be(0);
        endpoint.IsEnabled.Should().BeTrue();

        // 10 consecutive failures triggers auto-disable on the 10th
        for (var i = 1; i <= 9; i++)
        {
            endpoint.RecordDeliveryFailure(10).Should().BeFalse();
            endpoint.IsEnabled.Should().BeTrue();
        }

        var autoDisabled = endpoint.RecordDeliveryFailure(10);
        autoDisabled.Should().BeTrue();
        endpoint.IsEnabled.Should().BeFalse();
        endpoint.ConsecutiveFailures.Should().Be(10);
        endpoint.DisabledReason.Should().NotBeNullOrWhiteSpace();
    }
}
