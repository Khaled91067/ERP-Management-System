namespace ERP.Application.Features.Webhooks.Validators;

using ERP.Application.Features.Webhooks.Commands;
using ERP.Domain.Webhooks;

public sealed class CreateWebhookEndpointCommandValidator : AbstractValidator<CreateWebhookEndpointCommand>
{
    public CreateWebhookEndpointCommandValidator()
    {
        RuleFor(x => x.Url)
            .NotEmpty().WithMessage("Webhook URL is required.")
            .MaximumLength(2048).WithMessage("Webhook URL cannot exceed 2048 characters.");

        RuleFor(x => x.Description)
            .MaximumLength(500).WithMessage("Description cannot exceed 500 characters.");

        RuleFor(x => x.EventTypes)
            .NotEmpty().WithMessage("At least one event type must be selected.");

        RuleForEach(x => x.EventTypes)
            .Must(WebhookEventTypes.IsValidSubscribable)
            .WithMessage("Unsupported webhook event type '{PropertyValue}'.");
    }
}

public sealed class UpdateWebhookEndpointCommandValidator : AbstractValidator<UpdateWebhookEndpointCommand>
{
    public UpdateWebhookEndpointCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);

        RuleFor(x => x.Url)
            .NotEmpty().WithMessage("Webhook URL is required.")
            .MaximumLength(2048).WithMessage("Webhook URL cannot exceed 2048 characters.");

        RuleFor(x => x.Description)
            .MaximumLength(500).WithMessage("Description cannot exceed 500 characters.");

        RuleFor(x => x.EventTypes)
            .NotEmpty().WithMessage("At least one event type must be selected.");

        RuleForEach(x => x.EventTypes)
            .Must(WebhookEventTypes.IsValidSubscribable)
            .WithMessage("Unsupported webhook event type '{PropertyValue}'.");
    }
}
