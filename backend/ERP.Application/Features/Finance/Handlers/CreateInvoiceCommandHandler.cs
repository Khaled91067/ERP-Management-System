namespace ERP.Application.Features.Finance.Handlers;

using ERP.Application.Features.Finance.Commands;
using ERP.Domain.Sales.Invoices;
using ERP.Domain.Sales.Orders;

public sealed class CreateInvoiceCommandHandler : IRequestHandler<CreateInvoiceCommand, int>
{
    private readonly IInvoiceRepository _invoiceRepository;
    private readonly ICustomerRepository _customerRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICacheService _cacheService;
    private readonly IOrderRepository _orderRepository;

    public CreateInvoiceCommandHandler(
        IInvoiceRepository invoiceRepository,
        ICustomerRepository customerRepository,
        IUnitOfWork unitOfWork,
        ICacheService cacheService,
        IOrderRepository orderRepository)
    {
        _invoiceRepository = invoiceRepository;
        _customerRepository = customerRepository;
        _unitOfWork = unitOfWork;
        _cacheService = cacheService;
        _orderRepository = orderRepository;
    }

    public async Task<int> Handle(CreateInvoiceCommand request, CancellationToken cancellationToken)
    {
        var customer = await _customerRepository.GetByIdAsync(request.CustomerId, cancellationToken);
        if (customer is null)
            throw new NotFoundException("Customer", request.CustomerId);

        if (request.OrderId.HasValue)
        {
            var order = await _orderRepository.GetByIdAsync(request.OrderId.Value, cancellationToken);
            if (order is null)
                throw new NotFoundException("Order", request.OrderId.Value);

            if (order.CustomerId != request.CustomerId)
                throw new BusinessRuleValidationException("Order does not belong to the specified customer.");

            if (order.Status == OrderStatus.Cancelled)
                throw new BusinessRuleValidationException("Cannot create an invoice for a cancelled order.");

            if (await _invoiceRepository.ExistsNonCancelledForOrderAsync(request.OrderId.Value, cancellationToken))
                throw new ConflictException($"An active invoice already exists for order {request.OrderId.Value}.");
        }

        if (request.Lines is null || request.Lines.Count == 0)
            throw new BusinessRuleValidationException("Invoice must have at least one line item.");

        var invoice = new Invoice(
            orderId: request.OrderId,
            customerId: request.CustomerId,
            dueDate: request.DueDate);

        foreach (var line in request.Lines)
        {
            invoice.AddLine(
                line.Description,
                line.Quantity,
                line.UnitPrice,
                line.TaxRate);
        }

        _invoiceRepository.Add(invoice);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        await _cacheService.RemoveByPrefixAsync(CacheKeys.Finance.InvoicesPrefix(), cancellationToken);

        return invoice.Id;
    }
}
