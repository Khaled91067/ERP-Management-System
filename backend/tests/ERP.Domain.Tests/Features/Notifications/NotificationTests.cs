namespace ERP.Domain.Tests.Features.Notifications;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Communications;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Exceptions;
using ERP.Application.Common.Models;
using ERP.Application.Features.Catalog.Commands;
using ERP.Application.Features.Catalog.Handlers;
using ERP.Application.Features.Notifications.Commands;
using ERP.Application.Features.Notifications.Handlers;
using ERP.Application.Features.Notifications.Queries;
using ERP.Application.Features.Sales.Commands;
using ERP.Application.Features.Sales.Handlers;
using ERP.Domain.Catalog.Products;
using ERP.Domain.Identity.Permissions;
using ERP.Domain.Notifications;
using ERP.Domain.Sales.Customers;
using ERP.Domain.Sales.Orders;
using ERP.Domain.Tests.TestDoubles;

using FluentAssertions;

using Xunit;

public class NotificationTests
{
    [Fact]
    public async Task MarkNotificationAsRead_WhenOwnedByAnotherUser_ThrowsForbiddenException()
    {
        var notification = new Notification("10", NotificationType.LowStock, "Low Stock", "Item low", "/products", "low-stock-1").WithId(1);
        var repo = new InMemoryNotificationRepository(notification);
        var uow = new FakeUnitOfWork();
        var otherUser = new FakeCurrentUserService("99", "other@erpco.com");

        var handler = new MarkNotificationAsReadCommandHandler(repo, otherUser, uow);

        await FluentActions.Invoking(() => handler.Handle(new MarkNotificationAsReadCommand(1), CancellationToken.None))
            .Should().ThrowAsync<ForbiddenException>();

        notification.IsRead.Should().BeFalse();
        uow.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task GetMyNotifications_ReturnsOnlyCurrentUserNotifications()
    {
        var mine = new Notification("10", NotificationType.LowStock, "Mine", "My alert", "/products", "low-stock-1").WithId(1);
        var others = new Notification("20", NotificationType.InvoiceOverdue, "Other", "Other alert", "/invoices", "invoice-overdue-1").WithId(2);
        var repo = new InMemoryNotificationRepository(mine, others);
        var currentUser = new FakeCurrentUserService("10", "me@erpco.com");

        var handler = new GetMyNotificationsQueryHandler(repo, currentUser);
        var result = await handler.Handle(new GetMyNotificationsQuery(UnreadOnly: false, Page: 1, PageSize: 20), CancellationToken.None);

        result.Items.Should().HaveCount(1);
        result.Items[0].Id.Should().Be(1);
        result.Items[0].Title.Should().Be("Mine");
    }

    [Fact]
    public async Task AdjustStock_WhenDroppingBelowReorderLevel_DispatchesDeduplicatedLowStockNotification()
    {
        var product = new Product("Router", "RTR-1", 1, 500m, 300m, reorderLevel: 5).WithId(15);
        product.IncreaseStock(8);

        var productRepo = new FakeProductRepository(product);
        var uow = new FakeUnitOfWork();
        var cache = new FakeCacheService();
        var dispatcher = new DeduplicatingFakeNotificationDispatcher();

        var handler = new AdjustStockCommandHandler(productRepo, uow, cache, dispatcher);

        // First drop: 8 -> 4 (<= reorderLevel 5) => dispatches notification
        await handler.Handle(new AdjustStockCommand(15, -4), CancellationToken.None);
        // Second drop: 4 -> 2 (still <= reorderLevel 5) => deduplicated by referenceKey
        await handler.Handle(new AdjustStockCommand(15, -2), CancellationToken.None);

        dispatcher.Notifications.Should().HaveCount(1);
        var created = dispatcher.Notifications[0];
        created.Permission.Should().Be(Permissions.PurchaseOrders.Write);
        created.Type.Should().Be(NotificationType.LowStock);
        created.ReferenceKey.Should().Be("low-stock-15");
        created.ActionRoute.Should().Be("/products");
    }

    [Fact]
    public async Task CreateOrder_WhenStockDropsToReorderLevel_DispatchesLowStockNotification()
    {
        var customer = new Customer("Acme", "acme@example.com").WithId(1);
        var product = new Product("Switch", "SWT-1", 1, 800m, 500m, reorderLevel: 5).WithId(22);
        product.IncreaseStock(6);

        var dispatcher = new DeduplicatingFakeNotificationDispatcher();
        var handler = new CreateOrderCommandHandler(
            new FakeOrderRepository(),
            new InMemoryRepository<Customer>(customer),
            new FakeProductRepository(product),
            new FakeUnitOfWork(),
            new FakeCacheService(),
            dispatcher);

        await handler.Handle(new CreateOrderCommand(
            CustomerId: 1,
            PaymentMethod: PaymentMethod.Cash,
            ShippingAddress: "Cairo",
            Lines: [new CreateOrderLineCommand(22, 2, 800m)]), CancellationToken.None);

        product.StockQuantity.Should().Be(4);
        dispatcher.Notifications.Should().ContainSingle(n =>
            n.Permission == Permissions.PurchaseOrders.Write &&
            n.Type == NotificationType.LowStock &&
            n.ReferenceKey == "low-stock-22" &&
            n.ActionRoute == "/products");
    }

    private sealed class InMemoryNotificationRepository(params Notification[] notifications) : INotificationRepository
    {
        private readonly List<Notification> _items = [.. notifications];

        public Task<Notification?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
            => Task.FromResult(_items.FirstOrDefault(n => n.Id == id));

        public Task<PagedResult<Notification>> GetPagedForUserAsync(
            string userId,
            bool unreadOnly,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            var query = _items.Where(n => n.UserId == userId);
            if (unreadOnly) query = query.Where(n => !n.IsRead);
            var ordered = query.OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id).ToList();
            return Task.FromResult(new PagedResult<Notification>(
                ordered.Skip((page - 1) * pageSize).Take(pageSize).ToList(),
                ordered.Count,
                page,
                pageSize));
        }

        public Task<int> GetUnreadCountAsync(string userId, CancellationToken cancellationToken = default)
            => Task.FromResult(_items.Count(n => n.UserId == userId && !n.IsRead));

        public Task<int> MarkAllAsReadForUserAsync(string userId, CancellationToken cancellationToken = default)
        {
            var unread = _items.Where(n => n.UserId == userId && !n.IsRead).ToList();
            foreach (var n in unread) n.MarkAsRead();
            return Task.FromResult(unread.Count);
        }
    }

    private sealed class DeduplicatingFakeNotificationDispatcher : INotificationDispatcher
    {
        private readonly HashSet<string> _unreadKeys = [];
        public List<(string? UserId, string? Permission, NotificationType Type, string Title, string Message, string? ActionRoute, string? ReferenceKey)> Notifications { get; } = [];

        public Task NotifyUserAsync(
            string userId,
            NotificationType type,
            string title,
            string message,
            string? actionRoute = null,
            string? referenceKey = null,
            CancellationToken cancellationToken = default)
        {
            var dedupKey = $"u:{userId}:{referenceKey}";
            if (referenceKey is not null && !_unreadKeys.Add(dedupKey))
                return Task.CompletedTask;

            Notifications.Add((userId, null, type, title, message, actionRoute, referenceKey));
            return Task.CompletedTask;
        }

        public Task NotifyUsersWithPermissionAsync(
            string permission,
            NotificationType type,
            string title,
            string message,
            string? actionRoute = null,
            string? referenceKey = null,
            CancellationToken cancellationToken = default)
        {
            var dedupKey = $"p:{permission}:{referenceKey}";
            if (referenceKey is not null && !_unreadKeys.Add(dedupKey))
                return Task.CompletedTask;

            Notifications.Add((null, permission, type, title, message, actionRoute, referenceKey));
            return Task.CompletedTask;
        }
    }
}
