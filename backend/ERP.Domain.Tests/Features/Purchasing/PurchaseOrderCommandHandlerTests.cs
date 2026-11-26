namespace ERP.Domain.Tests.Features.Purchasing;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions;
using ERP.Application.Abstractions.Caching;
using ERP.Application.Abstractions.Common;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Exceptions;
using ERP.Application.Common.Models;
using ERP.Application.Features.PurchaseOrders.Commands;
using ERP.Application.Features.PurchaseOrders.Handlers;
using ERP.Domain.HR.Employees;
using ERP.Domain.Identity.Permissions;
using ERP.Domain.Purchasing.PurchaseOrders;
using ERP.Domain.Shared.Exceptions;

using FluentAssertions;

using Xunit;

public class PurchaseOrderCommandHandlerTests
{
    private static PurchaseOrder CreateSubmittedOrder(string? createdBy)
    {
        var po = new PurchaseOrder(supplierId: 1, DateTime.UtcNow.AddDays(5));
        typeof(PurchaseOrder).GetProperty(nameof(PurchaseOrder.Id))!.SetValue(po, 10);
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
            new FakeCurrentUserService("5", "buyer@erpco.com", Permissions.PurchaseOrders.Approve));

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
            new FakeCurrentUserService("6", "warehouse@erpco.com", Permissions.PurchaseOrders.Receive));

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
            new FakeCurrentUserService("8", "approver@erpco.com", Permissions.PurchaseOrders.Approve));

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
            new FakeCurrentUserService("12", "warehouse@erpco.com", Permissions.PurchaseOrders.Receive));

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
            new FakeCurrentUserService("5", "buyer@erpco.com", Permissions.PurchaseOrders.Write, Permissions.PurchaseOrders.Approve));

        var act = () => handler.Handle(new UpdatePurchaseOrderStatusCommand(10, "Received"), CancellationToken.None);

        await act.Should().ThrowAsync<ForbiddenException>();
        po.Status.Should().Be(PurchaseOrderStatus.Approved);
    }

    [Fact]
    public void PurchaseOrder_ApproveAndReceive_WithValidUserIds_RecordsUserIds()
    {
        var po = new PurchaseOrder(1, DateTime.UtcNow.AddDays(5));
        po.AddLine(1, 2, 10m);

        po.Approve(approvedByUserId: 12);
        po.ApprovedByUserId.Should().Be(12);

        po.Receive(receivedByUserId: 34);
        po.ReceivedByUserId.Should().Be(34);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void PurchaseOrder_ApproveAndReceive_WithInvalidUserId_ThrowsDomainException(int invalidUserId)
    {
        var po = new PurchaseOrder(1, DateTime.UtcNow.AddDays(5));
        po.AddLine(1, 2, 10m);

        FluentActions.Invoking(() => po.Approve(invalidUserId))
            .Should().Throw<BusinessRuleValidationException>();

        po.Approve(1);
        FluentActions.Invoking(() => po.Receive(invalidUserId))
            .Should().Throw<BusinessRuleValidationException>();
    }

    [Fact]
    public void Employee_LinkUser_ValidatesAndSetsOptionalUserId()
    {
        var employee = new Employee("Alice", "Smith", "alice@erp.com", "555", 1, "Analyst", DateTime.UtcNow, 5000m);
        employee.LinkUser(42);
        employee.UserId.Should().Be(42);

        employee.LinkUser(null);
        employee.UserId.Should().BeNull();

        FluentActions.Invoking(() => employee.LinkUser(0))
            .Should().Throw<BusinessRuleValidationException>();
    }

    private sealed class FakeCurrentUserService(string? userId, string? userName, params string[] permissions) : ICurrentUserService
    {
        public string? UserId => userId;
        public string? UserName => userName;
        public bool IsInRole(string role) => false;
        public IReadOnlyCollection<string> Permissions => permissions;
    }

    private sealed class FakePurchaseOrderRepository(params PurchaseOrder[] orders) : IPurchaseOrderRepository
    {
        private readonly List<PurchaseOrder> _orders = [.. orders];

        public Task<PurchaseOrder?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
            => Task.FromResult(_orders.FirstOrDefault(x => x.Id == id));

        public Task<PurchaseOrder?> GetByIdWithLinesAsync(int id, CancellationToken cancellationToken = default)
            => Task.FromResult(_orders.FirstOrDefault(x => x.Id == id));

        public Task<PagedResult<PurchaseOrder>> GetPagedAsync(QueryOptions<PurchaseOrder>? options = null, int page = 1, int pageSize = 20, CancellationToken cancellationToken = default)
            => Task.FromResult(new PagedResult<PurchaseOrder>(_orders, _orders.Count, page, pageSize));

        public void Add(PurchaseOrder entity) => _orders.Add(entity);
        public void Update(PurchaseOrder entity) { }
        public void Delete(PurchaseOrder entity) => _orders.Remove(entity);
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveCount { get; private set; }
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCount++;
            return Task.FromResult(1);
        }
    }

    private sealed class FakeCacheService : ICacheService
    {
        public Task RemoveAsync(string key, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RemoveByPrefixAsync(string prefix, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<T> GetOrCreateAsync<T>(string key, Func<CancellationToken, Task<T>> factory, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
            => factory(cancellationToken);
    }
}
