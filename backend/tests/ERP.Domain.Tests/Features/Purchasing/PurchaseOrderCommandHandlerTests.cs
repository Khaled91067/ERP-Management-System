namespace ERP.Domain.Tests.Features.Purchasing;

using System;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Common.Exceptions;
using ERP.Application.Features.PurchaseOrders.Commands;
using ERP.Application.Features.PurchaseOrders.EventHandlers;
using ERP.Application.Features.PurchaseOrders.Handlers;
using ERP.Application.Abstractions.Messaging;
using ERP.Domain.Catalog.Products;
using ERP.Domain.Identity.Permissions;
using ERP.Domain.Purchasing.PurchaseOrders;
using ERP.Domain.Shared.Exceptions;
using ERP.Domain.Tests.TestDoubles;

using FluentAssertions;

using Xunit;

public class PurchaseOrderCommandHandlerTests
{
    private static PurchaseOrder CreateSubmittedOrder(string? createdBy)
    {
        var po = new PurchaseOrder(supplierId: 1, DateTime.UtcNow.AddDays(5)).WithId(10);
        typeof(PurchaseOrder).GetProperty(nameof(PurchaseOrder.CreatedBy))!.SetValue(po, createdBy);
        po.AddLine(productId: 1, quantity: 3, unitCost: 25m);
        po.Submit();
        return po;
    }

    [Fact]
    public async Task Approve_WhenCreatorAttemptsSelfApproval_ThrowsSegregationOfDutiesViolation()
    {
        var po = CreateSubmittedOrder(createdBy: "5");
        var handler = new UpdatePurchaseOrderStatusCommandHandler(
            new FakePurchaseOrderRepository(po),
            new FakeUnitOfWork(),
            new FakeCacheService(),
            new FakeCurrentUserService("5", "buyer@erpco.com", null, Permissions.PurchaseOrders.Approve));

        var act = () => handler.Handle(new UpdatePurchaseOrderStatusCommand(10, "Approved"), CancellationToken.None);

        await act.Should().ThrowAsync<BusinessRuleValidationException>()
            .WithMessage("*Segregation of Duties*");
        po.Status.Should().Be(PurchaseOrderStatus.Submitted);
        po.ApprovedByUserId.Should().BeNull();
    }

    [Fact]
    public async Task Approve_WhenCallerLacksApprovePermission_ThrowsForbiddenException()
    {
        var po = CreateSubmittedOrder(createdBy: "5");
        var handler = new UpdatePurchaseOrderStatusCommandHandler(
            new FakePurchaseOrderRepository(po),
            new FakeUnitOfWork(),
            new FakeCacheService(),
            new FakeCurrentUserService("6", "warehouse@erpco.com", null, Permissions.PurchaseOrders.Receive));

        var act = () => handler.Handle(new UpdatePurchaseOrderStatusCommand(10, "Approved"), CancellationToken.None);

        await act.Should().ThrowAsync<ForbiddenException>();
        po.Status.Should().Be(PurchaseOrderStatus.Submitted);
    }

    [Fact]
    public async Task Approve_WhenDifferentUserWithPermission_ApprovesAndSetsApprovedByUserId()
    {
        var po = CreateSubmittedOrder(createdBy: "5");
        var uow = new FakeUnitOfWork();
        var handler = new UpdatePurchaseOrderStatusCommandHandler(
            new FakePurchaseOrderRepository(po),
            uow,
            new FakeCacheService(),
            new FakeCurrentUserService("8", "approver@erpco.com", null, Permissions.PurchaseOrders.Approve));

        var result = await handler.Handle(new UpdatePurchaseOrderStatusCommand(10, "Approved"), CancellationToken.None);

        result.Should().BeTrue();
        po.Status.Should().Be(PurchaseOrderStatus.Approved);
        po.ApprovedByUserId.Should().Be(8);
        uow.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Receive_WhenCallerHasReceivePermissionOnly_ReceivesAndSetsReceivedByUserId()
    {
        var po = CreateSubmittedOrder(createdBy: "5");
        po.Approve(8);
        var uow = new FakeUnitOfWork();
        var handler = new UpdatePurchaseOrderStatusCommandHandler(
            new FakePurchaseOrderRepository(po),
            uow,
            new FakeCacheService(),
            new FakeCurrentUserService("12", "warehouse@erpco.com", null, Permissions.PurchaseOrders.Receive));

        var result = await handler.Handle(new UpdatePurchaseOrderStatusCommand(10, "Received"), CancellationToken.None);

        result.Should().BeTrue();
        po.Status.Should().Be(PurchaseOrderStatus.Received);
        po.ReceivedByUserId.Should().Be(12);
        uow.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Receive_WhenCallerLacksReceivePermission_ThrowsForbiddenException()
    {
        var po = CreateSubmittedOrder(createdBy: "5");
        po.Approve(8);
        var handler = new UpdatePurchaseOrderStatusCommandHandler(
            new FakePurchaseOrderRepository(po),
            new FakeUnitOfWork(),
            new FakeCacheService(),
            new FakeCurrentUserService("5", "buyer@erpco.com", null, Permissions.PurchaseOrders.Write, Permissions.PurchaseOrders.Approve));

        var act = () => handler.Handle(new UpdatePurchaseOrderStatusCommand(10, "Received"), CancellationToken.None);

        await act.Should().ThrowAsync<ForbiddenException>();
        po.Status.Should().Be(PurchaseOrderStatus.Approved);
    }

    [Fact]
    public async Task PurchaseOrderReceivedDomainEventHandler_IncreasesStockForAllLines_AndInvalidatesProductCaches()
    {
        var product1 = new Product("CPU", "CPU-1", 1, 300m, 200m, 5).WithId(1);
        product1.IncreaseStock(10);

        var product2 = new Product("RAM", "RAM-2", 1, 100m, 60m, 5).WithId(2);
        product2.IncreaseStock(4);

        var po = new PurchaseOrder(supplierId: 1, DateTime.UtcNow.AddDays(5)).WithId(25);
        po.AddLine(productId: 1, quantity: 5, unitCost: 200m);
        po.AddLine(productId: 2, quantity: 8, unitCost: 60m);

        var poRepo = new FakePurchaseOrderRepository(po);
        var productRepo = new InMemoryRepository<Product>(product1, product2);
        var cacheService = new FakeCacheService();

        var eventHandler = new PurchaseOrderReceivedDomainEventHandler(poRepo, productRepo, cacheService);
        var notification = new DomainEventNotification<PurchaseOrderReceivedDomainEvent>(
            new PurchaseOrderReceivedDomainEvent(po.Id));

        await eventHandler.Handle(notification, CancellationToken.None);

        product1.StockQuantity.Should().Be(15);
        product2.StockQuantity.Should().Be(12);
        cacheService.RemovedKeys.Should().Contain("Catalog:Product:1");
        cacheService.RemovedKeys.Should().Contain("Catalog:Product:2");
        cacheService.RemovedPrefixes.Should().Contain("Catalog:Products");
    }

    [Fact]
    public async Task PurchaseOrderReceivedDomainEventHandler_WhenProductIsMissing_ThrowsNotFoundException()
    {
        var po = new PurchaseOrder(supplierId: 1, DateTime.UtcNow.AddDays(5)).WithId(25);
        po.AddLine(productId: 99, quantity: 3, unitCost: 50m);

        var eventHandler = new PurchaseOrderReceivedDomainEventHandler(
            new FakePurchaseOrderRepository(po),
            new InMemoryRepository<Product>(),
            new FakeCacheService());

        var notification = new DomainEventNotification<PurchaseOrderReceivedDomainEvent>(
            new PurchaseOrderReceivedDomainEvent(po.Id));

        await FluentActions.Invoking(() => eventHandler.Handle(notification, CancellationToken.None))
            .Should().ThrowAsync<NotFoundException>();
    }
}
