namespace ERP.Application.Features.Sales.Handlers;

using ERP.Application.Abstractions;
using ERP.Application.Abstractions.Caching;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Caching;
using ERP.Application.Features.Sales.Commands;
using ERP.Domain.Shared.Exceptions;

using MediatR;

public sealed class DeleteCustomerCommandHandler : IRequestHandler<DeleteCustomerCommand, bool>
{
    private readonly ICustomerRepository _customerRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICacheService _cacheService;

    public DeleteCustomerCommandHandler(
        ICustomerRepository customerRepository,
        IUnitOfWork unitOfWork,
        ICacheService cacheService)
    {
        _customerRepository = customerRepository;
        _unitOfWork = unitOfWork;
        _cacheService = cacheService;
    }

    public async Task<bool> Handle(DeleteCustomerCommand request, CancellationToken cancellationToken)
    {
        var customer = await _customerRepository.GetByIdAsync(request.Id, cancellationToken);
        if (customer is null)
            return false;

        if (await _customerRepository.HasOrdersOrInvoicesAsync(customer.Id, cancellationToken))
        {
            throw new BusinessRuleValidationException($"Cannot delete customer '{customer.Name}' because they have associated orders or invoices.");
        }

        _customerRepository.Delete(customer);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        await _cacheService.RemoveAsync(CacheKeys.Sales.CustomerById(customer.Id), cancellationToken);
        await _cacheService.RemoveByPrefixAsync(CacheKeys.Sales.CustomersPrefix(), cancellationToken);

        return true;
    }
}


