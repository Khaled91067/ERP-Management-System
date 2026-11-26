namespace ERP.Application.Features.PurchaseOrders.Handlers;

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions;
using ERP.Application.Abstractions.Caching;
using ERP.Application.Abstractions.Common;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Caching;
using ERP.Application.Common.Exceptions;
using ERP.Application.Features.PurchaseOrders.Commands;
using ERP.Domain.Identity.Permissions;
using ERP.Domain.Identity.Roles;
using ERP.Domain.Purchasing.PurchaseOrders;
using ERP.Domain.Shared.Exceptions;

using MediatR;

public sealed class UpdatePurchaseOrderStatusCommandHandler : IRequestHandler<UpdatePurchaseOrderStatusCommand, bool>
{
    private readonly IPurchaseOrderRepository _repository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICacheService _cacheService;
    private readonly ICurrentUserService _currentUserService;

    public UpdatePurchaseOrderStatusCommandHandler(
        IPurchaseOrderRepository repository,
        IUnitOfWork unitOfWork,
        ICacheService cacheService,
        ICurrentUserService currentUserService)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _cacheService = cacheService;
        _currentUserService = currentUserService;
    }

    public async Task<bool> Handle(UpdatePurchaseOrderStatusCommand request, CancellationToken cancellationToken)
    {
        var purchaseOrder = await _repository.GetByIdWithLinesAsync(request.Id, cancellationToken);

        if (purchaseOrder is null)
            return false;

        if (!Enum.TryParse<PurchaseOrderStatus>(request.Status, true, out var newStatus))
            throw new BusinessRuleValidationException($"Invalid status: {request.Status}. Valid values: Draft, Submitted, Approved, Received, Cancelled.");

        int? currentUserId = int.TryParse(_currentUserService.UserId, out var parsedId) && parsedId > 0
            ? parsedId
            : null;

        switch (newStatus)
        {
            case PurchaseOrderStatus.Submitted:
                EnsurePermission(Permissions.PurchaseOrders.Write, "You do not have permission to submit purchase orders.");
                purchaseOrder.Submit();
                break;

            case PurchaseOrderStatus.Approved:
                EnsurePermission(Permissions.PurchaseOrders.Approve, "You do not have permission to approve purchase orders.");
                if (!string.IsNullOrWhiteSpace(purchaseOrder.CreatedBy) &&
                    (string.Equals(purchaseOrder.CreatedBy, _currentUserService.UserId, StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(purchaseOrder.CreatedBy, _currentUserService.UserName, StringComparison.OrdinalIgnoreCase)))
                {
                    throw new BusinessRuleValidationException(
                        "Segregation of Duties violation: the creator of a purchase order cannot approve their own order.");
                }
                purchaseOrder.Approve(currentUserId);
                break;

            case PurchaseOrderStatus.Received:
                EnsurePermission(Permissions.PurchaseOrders.Receive, "You do not have permission to receive purchase orders.");
                purchaseOrder.Receive(currentUserId);
                break;

            case PurchaseOrderStatus.Cancelled:
                EnsurePermission(Permissions.PurchaseOrders.Write, "You do not have permission to cancel purchase orders.");
                purchaseOrder.Cancel();
                break;

            default:
                throw new BusinessRuleValidationException($"Cannot transition to status: {newStatus}");
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        await _cacheService.RemoveByPrefixAsync(CacheKeys.Purchasing.PurchaseOrdersPrefix(), cancellationToken);

        return true;
    }

    private void EnsurePermission(string permission, string message)
    {
        var allowed = _currentUserService.IsInRole(RoleConstants.Administrator) ||
                      _currentUserService.Permissions.Contains(permission, StringComparer.OrdinalIgnoreCase);

        if (!allowed)
        {
            throw new ForbiddenException(message);
        }
    }
}
