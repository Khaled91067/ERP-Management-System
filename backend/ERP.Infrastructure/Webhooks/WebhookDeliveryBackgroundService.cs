namespace ERP.Infrastructure.Webhooks;

using System.Text;

using ERP.Application.Abstractions;
using ERP.Application.Abstractions.Communications;
using ERP.Application.Abstractions.Webhooks;
using ERP.Domain.Identity.Permissions;
using ERP.Domain.Notifications;
using ERP.Domain.Webhooks;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

public sealed class WebhookDeliveryBackgroundService : BackgroundService
{
    public const string HttpClientName = "WebhookDelivery";
    private const int BatchSize = 25;
    private const int MaxConsecutiveFailures = 10;
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<WebhookDeliveryBackgroundService> _logger;

    public WebhookDeliveryBackgroundService(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<WebhookDeliveryBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var enabled = _configuration.GetValue("Webhooks:EnableBackgroundWorker", true);
        if (!enabled)
        {
            _logger.LogInformation("WebhookDeliveryBackgroundService is disabled by configuration.");
            return;
        }

        _logger.LogInformation("WebhookDeliveryBackgroundService started.");

        using var timer = new PeriodicTimer(PollInterval);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await ProcessDueDeliveriesAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            _logger.LogInformation("WebhookDeliveryBackgroundService stopping.");
        }
    }

    internal async Task ProcessDueDeliveriesAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var repository = scope.ServiceProvider.GetRequiredService<IWebhookRepository>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var urlValidator = scope.ServiceProvider.GetRequiredService<IWebhookUrlValidator>();
            var secretProtector = scope.ServiceProvider.GetRequiredService<IWebhookSecretProtector>();
            var signer = scope.ServiceProvider.GetRequiredService<IWebhookSigner>();
            var httpClientFactory = scope.ServiceProvider.GetRequiredService<IHttpClientFactory>();
            var notificationDispatcher = scope.ServiceProvider.GetRequiredService<INotificationDispatcher>();

            var utcNow = DateTime.UtcNow;
            var dueDeliveries = await repository.GetDueDeliveriesAsync(utcNow, BatchSize, cancellationToken);
            if (dueDeliveries.Count == 0)
                return;

            var httpClient = httpClientFactory.CreateClient(HttpClientName);

            foreach (var delivery in dueDeliveries)
            {
                if (cancellationToken.IsCancellationRequested)
                    break;

                await DeliverSingleAsync(
                    delivery,
                    urlValidator,
                    secretProtector,
                    signer,
                    httpClient,
                    notificationDispatcher,
                    cancellationToken);

                await unitOfWork.SaveChangesAsync(cancellationToken);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Unhandled error while processing webhook deliveries.");
        }
    }

    private async Task DeliverSingleAsync(
        WebhookDelivery delivery,
        IWebhookUrlValidator urlValidator,
        IWebhookSecretProtector secretProtector,
        IWebhookSigner signer,
        HttpClient httpClient,
        INotificationDispatcher notificationDispatcher,
        CancellationToken cancellationToken)
    {
        var utcNow = DateTime.UtcNow;
        var endpoint = delivery.WebhookEndpoint;

        if (endpoint is null || endpoint.IsDeleted || !endpoint.IsEnabled)
        {
            delivery.MarkAttemptFailed(null, "Webhook endpoint is disabled or deleted.", utcNow);
            return;
        }

        var validation = await urlValidator.ValidateAsync(endpoint.Url, cancellationToken);
        if (!validation.IsValid)
        {
            await HandleDeliveryFailureAsync(
                delivery,
                endpoint,
                null,
                $"SSRF validation failed: {validation.ErrorMessage}",
                utcNow,
                notificationDispatcher,
                cancellationToken);
            return;
        }

        string plaintextSecret;
        try
        {
            plaintextSecret = secretProtector.Unprotect(endpoint.EncryptedSecret);
        }
        catch (Exception ex)
        {
            await HandleDeliveryFailureAsync(
                delivery,
                endpoint,
                null,
                $"Failed to decrypt signing secret: {ex.Message}",
                utcNow,
                notificationDispatcher,
                cancellationToken);
            return;
        }

        var unixTimestamp = new DateTimeOffset(utcNow).ToUnixTimeSeconds();
        var signature = signer.Sign(plaintextSecret, delivery.PayloadJson, unixTimestamp);

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint.Url)
        {
            Content = new StringContent(delivery.PayloadJson, Encoding.UTF8, "application/json"),
        };

        request.Headers.TryAddWithoutValidation("X-Webhook-Id", delivery.EventId);
        request.Headers.TryAddWithoutValidation("Idempotency-Key", delivery.EventId);
        request.Headers.TryAddWithoutValidation("X-Webhook-Event", delivery.EventType);
        request.Headers.TryAddWithoutValidation("X-Webhook-Timestamp", signature.Timestamp.ToString());
        request.Headers.TryAddWithoutValidation("X-Webhook-Signature", signature.SignatureHeader);

        try
        {
            using var response = await httpClient.SendAsync(request, cancellationToken);
            var statusCode = (int)response.StatusCode;

            if (statusCode is >= 200 and < 300)
            {
                delivery.MarkDelivered(statusCode, DateTime.UtcNow);
                endpoint.RecordDeliverySuccess();
                return;
            }

            var errorBody = await ReadTruncatedBodyAsync(response, cancellationToken);
            var errorMessage = string.IsNullOrWhiteSpace(errorBody)
                ? $"HTTP {statusCode} {response.ReasonPhrase}"
                : $"HTTP {statusCode}: {errorBody}";

            await HandleDeliveryFailureAsync(
                delivery,
                endpoint,
                statusCode,
                errorMessage,
                DateTime.UtcNow,
                notificationDispatcher,
                cancellationToken);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            await HandleDeliveryFailureAsync(
                delivery,
                endpoint,
                null,
                "Request timed out after 10 seconds.",
                DateTime.UtcNow,
                notificationDispatcher,
                cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            await HandleDeliveryFailureAsync(
                delivery,
                endpoint,
                null,
                $"HTTP request failed: {ex.Message}",
                DateTime.UtcNow,
                notificationDispatcher,
                cancellationToken);
        }
    }

    private async Task HandleDeliveryFailureAsync(
        WebhookDelivery delivery,
        WebhookEndpoint endpoint,
        int? statusCode,
        string error,
        DateTime utcNow,
        INotificationDispatcher notificationDispatcher,
        CancellationToken cancellationToken)
    {
        delivery.MarkAttemptFailed(statusCode, error, utcNow);
        var autoDisabled = endpoint.RecordDeliveryFailure(MaxConsecutiveFailures);

        if (autoDisabled)
        {
            _logger.LogWarning(
                "Webhook endpoint {EndpointId} ({Url}) was auto-disabled after {MaxFailures} consecutive failures.",
                endpoint.Id,
                endpoint.Url,
                MaxConsecutiveFailures);

            await notificationDispatcher.NotifyUsersWithPermissionAsync(
                Permissions.WebhooksManage,
                NotificationType.WebhookDisabled,
                "Webhook Endpoint Disabled",
                $"Webhook endpoint {endpoint.Url} was automatically disabled after {MaxConsecutiveFailures} consecutive failures.",
                actionRoute: "/admin/webhooks",
                referenceKey: $"webhook-disabled-{endpoint.Id}",
                cancellationToken);
        }
    }

    private static async Task<string> ReadTruncatedBodyAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        try
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            return body.Length > 500 ? body[..500] : body;
        }
        catch
        {
            return string.Empty;
        }
    }
}
