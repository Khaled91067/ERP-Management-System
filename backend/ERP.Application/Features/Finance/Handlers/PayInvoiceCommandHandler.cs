namespace ERP.Application.Features.Finance.Handlers;

using ERP.Application.Abstractions.Webhooks;
using ERP.Application.Features.Finance.Commands;
using ERP.Domain.Webhooks;

public sealed class PayInvoiceCommandHandler : IRequestHandler<PayInvoiceCommand, bool>
{
    private readonly IInvoiceRepository _invoiceRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICacheService _cacheService;
    private readonly IWebhookEventPublisher? _webhookEventPublisher;

    public PayInvoiceCommandHandler(
        IInvoiceRepository invoiceRepository,
        IUnitOfWork unitOfWork,
        ICacheService cacheService,
        IWebhookEventPublisher? webhookEventPublisher = null)
    {
        _invoiceRepository = invoiceRepository;
        _unitOfWork = unitOfWork;
        _cacheService = cacheService;
        _webhookEventPublisher = webhookEventPublisher;
    }

    public async Task<bool> Handle(PayInvoiceCommand request, CancellationToken cancellationToken)
    {
        var invoice = await _invoiceRepository.GetByIdAsync(request.InvoiceId, cancellationToken);
        if (invoice is null)
            return false;

        invoice.Pay();

        _invoiceRepository.Update(invoice);

        if (_webhookEventPublisher is not null)
        {
            await _webhookEventPublisher.EnqueueAsync(
                WebhookEventTypes.InvoicePaid,
                new
                {
                    invoiceId = invoice.Id,
                    orderId = invoice.OrderId,
                    customerId = invoice.CustomerId,
                    totalAmount = invoice.TotalAmount.Amount,
                    paidAt = invoice.PaidAt
                },
                cancellationToken);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        await _cacheService.RemoveAsync(CacheKeys.Finance.InvoiceById(invoice.Id), cancellationToken);
        await _cacheService.RemoveByPrefixAsync(CacheKeys.Finance.InvoicesPrefix(), cancellationToken);

        return true;
    }
}


