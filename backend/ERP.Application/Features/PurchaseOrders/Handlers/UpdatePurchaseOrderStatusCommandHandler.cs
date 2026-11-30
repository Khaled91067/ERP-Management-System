namespace ERP.Application.Features.PurchaseOrders.Handlers;

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions;
using ERP.Application.Abstractions.Caching;
using ERP.Application.Abstractions.Common;
using ERP.Application.Abstractions.Communications;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Abstractions.Webhooks;
using ERP.Application.Common.Caching;
using ERP.Application.Common.Concurrency;
using ERP.Application.Common.Exceptions;
using ERP.Application.Features.PurchaseOrders.Commands;
using ERP.Domain.Identity.Permissions;
using ERP.Domain.Identity.Roles;
using ERP.Domain.Notifications;
using ERP.Domain.Purchasing.PurchaseOrders;
using ERP.Domain.Shared.Exceptions;
using ERP.Domain.Webhooks;

using MediatR;

public sealed class UpdatePurchaseOrderStatusCommandHandler : IRequestHandler<UpdatePurchaseOrderStatusCommand, bool>
{
    public const decimal MakerCheckerApprovalThreshold = 10_000m;

    private readonly IPurchaseOrderRepository _repository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICacheService _cacheService;
    private readonly ICurrentUserService _currentUserService;
    private readonly INotificationDispatcher _notificationDispatcher;
    private readonly IWebhookEventPublisher? _webhookEventPublisher;

    public UpdatePurchaseOrderStatusCommandHandler(
        IPurchaseOrderRepository repository,
        IUnitOfWork unitOfWork,
        ICacheService cacheService,
        ICurrentUserService currentUserService,
        INotificationDispatcher notificationDispatcher,
        IWebhookEventPublisher? webhookEventPublisher = null)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _cacheService = cacheService;
        _currentUserService = currentUserService;
        _notificationDispatcher = notificationDispatcher;
        _webhookEventPublisher = webhookEventPublisher;
    }

    public async Task<bool> Handle(UpdatePurchaseOrderStatusCommand request, CancellationToken cancellationToken)
    {
        var purchaseOrder = await _repository.GetByIdWithLinesAsync(request.Id, cancellationToken);

        if (purchaseOrder is null)
            return false;

        RowVersionHelper.ApplyIfPresent(_repository, purchaseOrder, request.RowVersion);

        if (!Enum.TryParse<PurchaseOrderStatus>(request.Status, true, out var newStatus))
        {
            throw new BusinessRuleValidationException(
                $"Invalid status: {request.Status}. Valid values: Draft, Submitted, Approved, Received, Cancelled.");
        }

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

                var isAdministrator = _currentUserService.IsInRole(RoleConstants.Administrator);
                var isCreator = !string.IsNullOrWhiteSpace(purchaseOrder.CreatedBy) &&
                    (string.Equals(purchaseOrder.CreatedBy, _currentUserService.UserId, StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(purchaseOrder.CreatedBy, _currentUserService.UserName, StringComparison.OrdinalIgnoreCase));

                if (!isAdministrator && isCreator && purchaseOrder.TotalAmount.Amount >= MakerCheckerApprovalThreshold)
                {
                    throw new BusinessRuleValidationException(
                        $"Segregation of Duties violation: purchase orders of {MakerCheckerApprovalThreshold:N0} EGP "
                        + "or more cannot be approved by their creator.");
                }

                purchaseOrder.Approve(currentUserId);
                break;

            case PurchaseOrderStatus.Received:
                EnsurePermission(Permissions.PurchaseOrders.Receive, "You do not have permission to receive purchase orders.");
                purchaseOrder.Receive(currentUserId);
                if (_webhookEventPublisher is not null)
                {
                    await _webhookEventPublisher.EnqueueAsync(
                        WebhookEventTypes.PurchaseOrderReceived,
                        new
                        {
                            purchaseOrderId = purchaseOrder.Id,
                            supplierId = purchaseOrder.SupplierId,
                            totalAmount = purchaseOrder.TotalAmount.Amount,
                            receivedByUserId = currentUserId,
                            lineCount = purchaseOrder.PurchaseOrderLines.Count
                        },
                        cancellationToken);
                }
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

        if (newStatus == PurchaseOrderStatus.Received)
        {
            foreach (var line in purchaseOrder.PurchaseOrderLines)
            {
                await _cacheService.RemoveAsync(CacheKeys.Catalog.ProductById(line.ProductId), cancellationToken);
            }

            await _cacheService.RemoveByPrefixAsync(CacheKeys.Catalog.ProductsPrefix(), cancellationToken);
        }

        if (newStatus == PurchaseOrderStatus.Approved)
        {
            await _notificationDispatcher.NotifyUsersWithPermissionAsync(
                Permissions.PurchaseOrders.Receive,
                NotificationType.PurchaseOrderApproved,
                $"PO-{purchaseOrder.Id:D5} Approved",
                $"Purchase order PO-{purchaseOrder.Id:D5} ({purchaseOrder.TotalAmount.Amount:N2} EGP) is approved and ready to receive.",
                actionRoute: "/purchase-orders",
                referenceKey: $"po-approved-{purchaseOrder.Id}",
                cancellationToken);
        }
        else if (newStatus == PurchaseOrderStatus.Received &&
                 !string.IsNullOrWhiteSpace(purchaseOrder.CreatedBy) &&
                 int.TryParse(purchaseOrder.CreatedBy, out var creatorId) &&
                 creatorId > 0)
        {
            await _notificationDispatcher.NotifyUserAsync(
                purchaseOrder.CreatedBy,
                NotificationType.PurchaseOrderReceived,
                $"PO-{purchaseOrder.Id:D5} Received",
                $"Purchase order PO-{purchaseOrder.Id:D5} has been received into inventory.",
                actionRoute: "/purchase-orders",
                referenceKey: $"po-received-{purchaseOrder.Id}",
                cancellationToken);
        }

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
