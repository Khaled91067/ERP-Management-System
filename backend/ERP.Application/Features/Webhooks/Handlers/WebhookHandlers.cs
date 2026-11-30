namespace ERP.Application.Features.Webhooks.Handlers;

using System.Text.Json;

using ERP.Application.Abstractions.Common;
using ERP.Application.Abstractions.Webhooks;
using ERP.Application.Common.Concurrency;
using ERP.Application.Features.Webhooks.Commands;
using ERP.Application.Features.Webhooks.DTOs;
using ERP.Application.Features.Webhooks.Queries;
using ERP.Domain.Webhooks;

internal static class WebhookMappings
{
    internal static readonly JsonSerializerOptions PayloadJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static WebhookEndpointDto ToDto(WebhookEndpoint endpoint) => new(
        endpoint.Id,
        endpoint.Url,
        endpoint.Description,
        endpoint.GetEventTypes(),
        endpoint.IsEnabled,
        endpoint.ConsecutiveFailures,
        endpoint.DisabledReason,
        endpoint.CreatedAt,
        endpoint.LastModifiedAt,
        RowVersionHelper.Encode(endpoint.RowVersion));

    public static WebhookDeliveryDto ToDto(WebhookDelivery delivery) => new(
        delivery.Id,
        delivery.WebhookEndpointId,
        delivery.EventId,
        delivery.EventType,
        delivery.Status.ToString(),
        delivery.AttemptCount,
        delivery.MaxAttempts,
        delivery.NextAttemptAt,
        delivery.LastResponseCode,
        delivery.LastError,
        delivery.CreatedAt,
        delivery.CompletedAt);
}

public sealed class GetWebhookEndpointsQueryHandler(IWebhookRepository repository)
    : IRequestHandler<GetWebhookEndpointsQuery, IReadOnlyList<WebhookEndpointDto>>
{
    public async Task<IReadOnlyList<WebhookEndpointDto>> Handle(
        GetWebhookEndpointsQuery request,
        CancellationToken cancellationToken)
    {
        var endpoints = await repository.GetAllNoTrackingAsync(cancellationToken);
        return endpoints.Select(WebhookMappings.ToDto).ToList();
    }
}

public sealed class GetWebhookEndpointByIdQueryHandler(IWebhookRepository repository)
    : IRequestHandler<GetWebhookEndpointByIdQuery, WebhookEndpointDto?>
{
    public async Task<WebhookEndpointDto?> Handle(
        GetWebhookEndpointByIdQuery request,
        CancellationToken cancellationToken)
    {
        var endpoint = await repository.GetByIdNoTrackingAsync(request.Id, cancellationToken);
        return endpoint is null ? null : WebhookMappings.ToDto(endpoint);
    }
}

public sealed class GetWebhookDeliveriesQueryHandler(IWebhookRepository repository)
    : IRequestHandler<GetWebhookDeliveriesQuery, PagedResult<WebhookDeliveryDto>?>
{
    public async Task<PagedResult<WebhookDeliveryDto>?> Handle(
        GetWebhookDeliveriesQuery request,
        CancellationToken cancellationToken)
    {
        var endpoint = await repository.GetByIdNoTrackingAsync(request.EndpointId, cancellationToken);
        if (endpoint is null)
            return null;

        var paged = await repository.GetDeliveriesForEndpointNoTrackingAsync(
            request.EndpointId,
            request.Page,
            request.PageSize,
            cancellationToken);

        return paged.Map(WebhookMappings.ToDto);
    }
}

public sealed class CreateWebhookEndpointCommandHandler(
    IWebhookRepository repository,
    IWebhookUrlValidator urlValidator,
    IWebhookSecretProtector secretProtector,
    ICurrentUserService currentUserService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CreateWebhookEndpointCommand, CreateWebhookEndpointResponse>
{
    public async Task<CreateWebhookEndpointResponse> Handle(
        CreateWebhookEndpointCommand request,
        CancellationToken cancellationToken)
    {
        var validation = await urlValidator.ValidateAsync(request.Url, cancellationToken);
        if (!validation.IsValid)
            throw new BusinessRuleValidationException(validation.ErrorMessage ?? "Webhook URL is not allowed.");

        var plaintextSecret = secretProtector.GenerateSecret();
        var encryptedSecret = secretProtector.Protect(plaintextSecret);

        int? createdByUserId = int.TryParse(currentUserService.UserId, out var parsed) && parsed > 0
            ? parsed
            : null;

        var endpoint = WebhookEndpoint.Create(
            request.Url,
            request.EventTypes,
            encryptedSecret,
            request.Description,
            createdByUserId,
            request.IsEnabled);

        repository.Add(endpoint);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new CreateWebhookEndpointResponse(WebhookMappings.ToDto(endpoint), plaintextSecret);
    }
}

public sealed class UpdateWebhookEndpointCommandHandler(
    IWebhookRepository repository,
    IWebhookUrlValidator urlValidator,
    IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateWebhookEndpointCommand, bool>
{
    public async Task<bool> Handle(
        UpdateWebhookEndpointCommand request,
        CancellationToken cancellationToken)
    {
        var endpoint = await repository.GetByIdAsync(request.Id, cancellationToken);
        if (endpoint is null)
            return false;

        var validation = await urlValidator.ValidateAsync(request.Url, cancellationToken);
        if (!validation.IsValid)
            throw new BusinessRuleValidationException(validation.ErrorMessage ?? "Webhook URL is not allowed.");

        RowVersionHelper.ApplyIfPresent(repository, endpoint, request.RowVersion);
        endpoint.Update(request.Url, request.EventTypes, request.Description, request.IsEnabled);

        repository.Update(endpoint);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public sealed class DeleteWebhookEndpointCommandHandler(
    IWebhookRepository repository,
    IUnitOfWork unitOfWork)
    : IRequestHandler<DeleteWebhookEndpointCommand, bool>
{
    public async Task<bool> Handle(
        DeleteWebhookEndpointCommand request,
        CancellationToken cancellationToken)
    {
        var endpoint = await repository.GetByIdAsync(request.Id, cancellationToken);
        if (endpoint is null)
            return false;

        endpoint.Disable("Deleted by administrator.");
        repository.Delete(endpoint);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public sealed class RotateWebhookSecretCommandHandler(
    IWebhookRepository repository,
    IWebhookSecretProtector secretProtector,
    IUnitOfWork unitOfWork)
    : IRequestHandler<RotateWebhookSecretCommand, RotateWebhookSecretResponse?>
{
    public async Task<RotateWebhookSecretResponse?> Handle(
        RotateWebhookSecretCommand request,
        CancellationToken cancellationToken)
    {
        var endpoint = await repository.GetByIdAsync(request.Id, cancellationToken);
        if (endpoint is null)
            return null;

        var newPlaintextSecret = secretProtector.GenerateSecret();
        var newEncryptedSecret = secretProtector.Protect(newPlaintextSecret);
        endpoint.RotateSecret(newEncryptedSecret);

        repository.Update(endpoint);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new RotateWebhookSecretResponse(endpoint.Id, newPlaintextSecret);
    }
}

public sealed class SendTestWebhookCommandHandler(
    IWebhookRepository repository,
    IUnitOfWork unitOfWork)
    : IRequestHandler<SendTestWebhookCommand, SendTestWebhookResponse?>
{
    public async Task<SendTestWebhookResponse?> Handle(
        SendTestWebhookCommand request,
        CancellationToken cancellationToken)
    {
        var endpoint = await repository.GetByIdNoTrackingAsync(request.Id, cancellationToken);
        if (endpoint is null)
            return null;

        var utcNow = DateTime.UtcNow;
        var eventId = $"evt_{Guid.NewGuid():N}";
        var envelope = new
        {
            id = eventId,
            @event = WebhookEventTypes.WebhookTest,
            timestamp = utcNow,
            data = new
            {
                endpointId = endpoint.Id,
                message = "Test webhook event from ERP Management System."
            }
        };

        var payloadJson = JsonSerializer.Serialize(envelope, WebhookMappings.PayloadJsonOptions);
        var delivery = WebhookDelivery.Create(
            endpoint.Id,
            eventId,
            WebhookEventTypes.WebhookTest,
            payloadJson,
            utcNow);

        repository.AddDelivery(delivery);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new SendTestWebhookResponse(delivery.Id, eventId);
    }
}

public sealed class RetryWebhookDeliveryCommandHandler(
    IWebhookRepository repository,
    IUnitOfWork unitOfWork)
    : IRequestHandler<RetryWebhookDeliveryCommand, bool>
{
    public async Task<bool> Handle(
        RetryWebhookDeliveryCommand request,
        CancellationToken cancellationToken)
    {
        var delivery = await repository.GetDeliveryByIdAsync(request.DeliveryId, cancellationToken);
        if (delivery is null)
            return false;

        delivery.ScheduleManualRetry(DateTime.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}
