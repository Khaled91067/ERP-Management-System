namespace ERP.Api.Controllers;

using ERP.Application.Common.Models;
using ERP.Application.Features.Webhooks.Commands;
using ERP.Application.Features.Webhooks.DTOs;
using ERP.Application.Features.Webhooks.Queries;

using Microsoft.AspNetCore.Authorization;

[ApiController]
[Route("api")]
[Authorize]
[HasPermission(Permissions.WebhooksManage)]
public sealed class WebhooksController : ControllerBase
{
    private readonly IMediator _mediator;

    public WebhooksController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet("webhook-endpoints")]
    [ProducesResponseType(typeof(IReadOnlyList<WebhookEndpointDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<WebhookEndpointDto>>> GetEndpoints(CancellationToken cancellationToken)
    {
        var endpoints = await _mediator.Send(new GetWebhookEndpointsQuery(), cancellationToken);
        return Ok(endpoints);
    }

    [HttpGet("webhook-endpoints/{id:int}")]
    [ProducesResponseType(typeof(WebhookEndpointDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WebhookEndpointDto>> GetEndpointById(int id, CancellationToken cancellationToken)
    {
        var endpoint = await _mediator.Send(new GetWebhookEndpointByIdQuery(id), cancellationToken);
        if (endpoint is null)
            return NotFound();

        return Ok(endpoint);
    }

    [HttpPost("webhook-endpoints")]
    [ProducesResponseType(typeof(CreateWebhookEndpointResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CreateWebhookEndpointResponse>> CreateEndpoint(
        [FromBody] CreateWebhookEndpointRequest request,
        CancellationToken cancellationToken)
    {
        var command = new CreateWebhookEndpointCommand(
            request.Url,
            request.EventTypes,
            request.Description,
            request.IsEnabled);

        var result = await _mediator.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetEndpointById), new { id = result.Endpoint.Id }, result);
    }

    [HttpPut("webhook-endpoints/{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateEndpoint(
        int id,
        [FromBody] UpdateWebhookEndpointRequest request,
        CancellationToken cancellationToken)
    {
        var command = new UpdateWebhookEndpointCommand(
            id,
            request.Url,
            request.EventTypes,
            request.Description,
            request.IsEnabled,
            request.RowVersion);

        var updated = await _mediator.Send(command, cancellationToken);
        if (!updated)
            return NotFound();

        return NoContent();
    }

    [HttpDelete("webhook-endpoints/{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteEndpoint(int id, CancellationToken cancellationToken)
    {
        var deleted = await _mediator.Send(new DeleteWebhookEndpointCommand(id), cancellationToken);
        if (!deleted)
            return NotFound();

        return NoContent();
    }

    [HttpPost("webhook-endpoints/{id:int}/rotate-secret")]
    [ProducesResponseType(typeof(RotateWebhookSecretResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RotateWebhookSecretResponse>> RotateSecret(
        int id,
        CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new RotateWebhookSecretCommand(id), cancellationToken);
        if (result is null)
            return NotFound();

        return Ok(result);
    }

    [HttpPost("webhook-endpoints/{id:int}/test")]
    [ProducesResponseType(typeof(SendTestWebhookResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SendTestWebhookResponse>> SendTest(
        int id,
        CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new SendTestWebhookCommand(id), cancellationToken);
        if (result is null)
            return NotFound();

        return Accepted(result);
    }

    [HttpGet("webhook-endpoints/{id:int}/deliveries")]
    [ProducesResponseType(typeof(PagedResult<WebhookDeliveryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagedResult<WebhookDeliveryDto>>> GetDeliveries(
        int id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _mediator.Send(new GetWebhookDeliveriesQuery(id, page, pageSize), cancellationToken);
        if (result is null)
            return NotFound();

        return Ok(result);
    }

    [HttpPost("webhook-deliveries/{id:int}/retry")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RetryDelivery(int id, CancellationToken cancellationToken)
    {
        var retried = await _mediator.Send(new RetryWebhookDeliveryCommand(id), cancellationToken);
        if (!retried)
            return NotFound();

        return Accepted();
    }
}

public sealed record CreateWebhookEndpointRequest(
    string Url,
    IReadOnlyList<string> EventTypes,
    string? Description = null,
    bool IsEnabled = true);

public sealed record UpdateWebhookEndpointRequest(
    string Url,
    IReadOnlyList<string> EventTypes,
    string? Description = null,
    bool IsEnabled = true,
    string? RowVersion = null);
