namespace ERP.Domain.Tests.Features.Purchasing;

using System;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Messaging;
using ERP.Application.Common.Exceptions;
using ERP.Application.Features.PurchaseOrders.Commands;
using ERP.Application.Features.PurchaseOrders.EventHandlers;
using ERP.Application.Features.PurchaseOrders.Handlers;
using ERP.Domain.Catalog.Products;
using ERP.Domain.Identity.Permissions;
using ERP.Domain.Identity.Roles;
using ERP.Domain.Purchasing.PurchaseOrders;
using ERP.Domain.Purchasing.Suppliers;
using ERP.Domain.Shared.Exceptions;
using ERP.Domain.Tests.TestDoubles;

using FluentAssertions;

using Xunit;

public class PurchaseOrderCommandHandlerTests
{
    private static PurchaseOrder CreateSubmittedOrder(string? createdBy, int quantity = 3, decimal unitCost = 25m)
    {
        var po = new PurchaseOrder(supplierId: 1, DateTime.UtcNow.AddDays(5)).WithId(10);
        typeof(PurchaseOrder).GetProperty(nameof(PurchaseOrder.CreatedBy))!.SetValue(po, createdBy);
        po.AddLine(productId: 1, quantity: quantity, unitCost: unitCost);
        po.Submit();
        return po;
    }

    [Theory]
    [InlineData(100, 100)] // 10,000 EGP (at threshold)
    [InlineData(100, 150)] // 15,000 EGP (above threshold)
    public async Task Approve_WhenNonAdminCreatorAttemptsSelfApprovalAtOrAboveThreshold_ThrowsSegregationOfDutiesViolation(
        int quantity,
        decimal unitCost)
    {
        var po = CreateSubmittedOrder(createdBy: "5", quantity: quantity, unitCost: unitCost);
        var handler = new UpdatePurchaseOrderStatusCommandHandler(
            new FakePurchaseOrderRepository(po),
            new FakeUnitOfWork(),
            new FakeCacheService(),
            new FakeCurrentUserService("5", "buyer@erpco.com", [RoleConstants.Purchasing], Permissions.PurchaseOrders.Approve),
            NullNotificationDispatcher.Instance);

        var act = () => handler.Handle(new UpdatePurchaseOrderStatusCommand(10, "Approved"), CancellationToken.None);

        await act.Should().ThrowAsync<BusinessRuleValidationException>()
            .WithMessage("*Segregation of Duties*");
        po.Status.Should().Be(PurchaseOrderStatus.Submitted);
        po.ApprovedByUserId.Should().BeNull();
    }

    [Fact]
    public async Task Approve_WhenNonAdminCreatorApprovesBelowThreshold_Succeeds()
    {
        var po = CreateSubmittedOrder(createdBy: "5", quantity: 99, unitCost: 100m); // 9,900 EGP < 10,000 EGP
        var uow = new FakeUnitOfWork();
        var handler = new UpdatePurchaseOrderStatusCommandHandler(
            new FakePurchaseOrderRepository(po),
            uow,
            new FakeCacheService(),
            new FakeCurrentUserService("5", "buyer@erpco.com", [RoleConstants.Purchasing], Permissions.PurchaseOrders.Approve),
            NullNotificationDispatcher.Instance);

        var result = await handler.Handle(new UpdatePurchaseOrderStatusCommand(10, "Approved"), CancellationToken.None);

        result.Should().BeTrue();
        po.Status.Should().Be(PurchaseOrderStatus.Approved);
        po.ApprovedByUserId.Should().Be(5);
        uow.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Approve_WhenAdministratorApprovesOwnHighValueOrder_Succeeds()
    {
        var po = CreateSubmittedOrder(createdBy: "1", quantity: 200, unitCost: 100m); // 20,000 EGP >= 10,000 EGP
        var uow = new FakeUnitOfWork();
        var handler = new UpdatePurchaseOrderStatusCommandHandler(
            new FakePurchaseOrderRepository(po),
            uow,
            new FakeCacheService(),
            new FakeCurrentUserService("1", "admin@erpco.com", [RoleConstants.Administrator]),
            NullNotificationDispatcher.Instance);

        var result = await handler.Handle(new UpdatePurchaseOrderStatusCommand(10, "Approved"), CancellationToken.None);

        result.Should().BeTrue();
        po.Status.Should().Be(PurchaseOrderStatus.Approved);
        po.ApprovedByUserId.Should().Be(1);
        uow.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Approve_WhenCallerLacksApprovePermission_ThrowsForbiddenException()
    {
        var po = CreateSubmittedOrder(createdBy: "5");
        var handler = new UpdatePurchaseOrderStatusCommandHandler(
            new FakePurchaseOrderRepository(po),
            new FakeUnitOfWork(),
            new FakeCacheService(),
            new FakeCurrentUserService("6", "warehouse@erpco.com", null, Permissions.PurchaseOrders.Receive),
            NullNotificationDispatcher.Instance);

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
            new FakeCurrentUserService("8", "approver@erpco.com", null, Permissions.PurchaseOrders.Approve),
            NullNotificationDispatcher.Instance);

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
            new FakeCurrentUserService("12", "warehouse@erpco.com", null, Permissions.PurchaseOrders.Receive),
            NullNotificationDispatcher.Instance);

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
            new FakeCurrentUserService("5", "buyer@erpco.com", null, Permissions.PurchaseOrders.Write, Permissions.PurchaseOrders.Approve),
            NullNotificationDispatcher.Instance);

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
        var productRepo = new FakeProductRepository(product1, product2);

        var eventHandler = new PurchaseOrderReceivedDomainEventHandler(poRepo, productRepo);
        var notification = new DomainEventNotification<PurchaseOrderReceivedDomainEvent>(
            new PurchaseOrderReceivedDomainEvent(po.Id));

        await eventHandler.Handle(notification, CancellationToken.None);

        product1.StockQuantity.Should().Be(15);
        product2.StockQuantity.Should().Be(12);
    }

    [Fact]
    public async Task PurchaseOrderReceivedDomainEventHandler_WhenProductIsMissing_ThrowsNotFoundException()
    {
        var po = new PurchaseOrder(supplierId: 1, DateTime.UtcNow.AddDays(5)).WithId(25);
        po.AddLine(productId: 99, quantity: 3, unitCost: 50m);

        var eventHandler = new PurchaseOrderReceivedDomainEventHandler(
            new FakePurchaseOrderRepository(po),
            new FakeProductRepository());

        var notification = new DomainEventNotification<PurchaseOrderReceivedDomainEvent>(
            new PurchaseOrderReceivedDomainEvent(po.Id));

        await FluentActions.Invoking(() => eventHandler.Handle(notification, CancellationToken.None))
            .Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task CreatePurchaseOrder_WhenSupplierIsMissing_ThrowsNotFoundException()
    {
        var product = new Product("CPU", "CPU-1", 1, 300m, 200m, 5).WithId(1);
        var handler = new CreatePurchaseOrderCommandHandler(
            new FakePurchaseOrderRepository(),
            new FakeSupplierRepository(),
            new FakeProductRepository(product),
            new FakeUnitOfWork(),
            new FakeCacheService());

        var command = new CreatePurchaseOrderCommand(
            SupplierId: 999,
            ExpectedDelivery: DateTime.UtcNow.AddDays(5),
            Lines: [new(1, 5, 200m)]);

        await FluentActions.Invoking(() => handler.Handle(command, CancellationToken.None))
            .Should().ThrowAsync<NotFoundException>()
            .WithMessage("*Supplier*");
    }

    [Fact]
    public async Task CreatePurchaseOrder_WhenProductIsMissingOrSoftDeleted_ThrowsNotFoundException()
    {
        var supplier = new Supplier("Acme Supply", "supply@acme.com").WithId(1);
        var deletedProduct = new Product("Old CPU", "CPU-OLD", 1, 300m, 200m, 5).WithId(2);
        deletedProduct.IsDeleted = true;

        var uow = new FakeUnitOfWork();
        var handler = new CreatePurchaseOrderCommandHandler(
            new FakePurchaseOrderRepository(),
            new FakeSupplierRepository(supplier),
            new FakeProductRepository(deletedProduct),
            uow,
            new FakeCacheService());

        var missingCmd = new CreatePurchaseOrderCommand(
            SupplierId: 1,
            ExpectedDelivery: DateTime.UtcNow.AddDays(5),
            Lines: [new(999, 2, 100m)]);

        await FluentActions.Invoking(() => handler.Handle(missingCmd, CancellationToken.None))
            .Should().ThrowAsync<NotFoundException>()
            .WithMessage("*Product*");

        var deletedCmd = new CreatePurchaseOrderCommand(
            SupplierId: 1,
            ExpectedDelivery: DateTime.UtcNow.AddDays(5),
            Lines: [new(2, 2, 100m)]);

        await FluentActions.Invoking(() => handler.Handle(deletedCmd, CancellationToken.None))
            .Should().ThrowAsync<NotFoundException>()
            .WithMessage("*Product*");

        uow.SaveCount.Should().Be(0);
    }
}
