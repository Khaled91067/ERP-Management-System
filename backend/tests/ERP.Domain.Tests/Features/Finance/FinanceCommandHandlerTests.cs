namespace ERP.Domain.Tests.Features.Finance;

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Features.Finance.Commands;
using ERP.Application.Features.Finance.Handlers;
using ERP.Domain.Sales.Customers;
using ERP.Domain.Sales.Invoices;
using ERP.Domain.Sales.Orders;
using ERP.Domain.Shared.Exceptions;
using ERP.Domain.Tests.TestDoubles;

using FluentAssertions;

using Xunit;

public class FinanceCommandHandlerTests
{
    private static DateTime FutureDueDate => DateTime.UtcNow.Date.AddDays(14);

    [Fact]
    public async Task CreateInvoiceCommandHandler_WithStandaloneInvoice_CreatesInvoiceWithoutOrderId()
    {
        // Arrange
        var customer = new Customer("ACME Corp", "billing@acme.com");
        var invoiceRepo = new FakeInvoiceRepository();
        var customerRepo = new FakeCustomerRepository(customer);
        var unitOfWork = new FakeUnitOfWork();
        var cacheService = new FakeCacheService();

        var handler = new CreateInvoiceCommandHandler(invoiceRepo, customerRepo, unitOfWork, cacheService, new FakeOrderRepository());
        var command = new CreateInvoiceCommand(
            CustomerId: customer.Id,
            DueDate: FutureDueDate,
            Lines: [new("Consulting Services", 10, 150m, 5m)],
            OrderId: null);

        // Act
        var resultId = await handler.Handle(command, CancellationToken.None);

        // Assert
        invoiceRepo.Invoices.Should().HaveCount(1);
        var created = invoiceRepo.Invoices[0];
        created.OrderId.Should().BeNull();
        created.CustomerId.Should().Be(customer.Id);
        created.Status.Should().Be(InvoiceStatus.Draft);
        created.TotalAmount.Amount.Should().Be(10 * 150m * 1.05m);
        unitOfWork.SaveCount.Should().Be(1);
        cacheService.RemovedPrefixes.Should().Contain("Finance:Invoices");
    }

    [Fact]
    public async Task CreateInvoiceCommandHandler_WithOrderId_CreatesInvoiceLinkedToOrder()
    {
        // Arrange
        var customer = new Customer("ACME Corp", "billing@acme.com").WithId(1);
        var order = new Order(customer.Id, PaymentMethod.Cash, "123 Main St").WithId(42);
        var invoiceRepo = new FakeInvoiceRepository();
        var customerRepo = new FakeCustomerRepository(customer);
        var orderRepo = new FakeOrderRepository(order);
        var unitOfWork = new FakeUnitOfWork();
        var cacheService = new FakeCacheService();

        var handler = new CreateInvoiceCommandHandler(invoiceRepo, customerRepo, unitOfWork, cacheService, orderRepo);
        var command = new CreateInvoiceCommand(
            CustomerId: customer.Id,
            DueDate: FutureDueDate,
            Lines: [new("Hardware Setup", 1, 500m, 0m)],
            OrderId: 42);

        // Act
        var resultId = await handler.Handle(command, CancellationToken.None);

        // Assert
        var created = invoiceRepo.Invoices[0];
        created.OrderId.Should().Be(42);
        created.CustomerId.Should().Be(customer.Id);
    }

    [Fact]
    public async Task CreateInvoiceCommandHandler_WithNonExistentCustomer_ThrowsNotFoundException()
    {
        // Arrange
        var invoiceRepo = new FakeInvoiceRepository();
        var customerRepo = new FakeCustomerRepository();
        var unitOfWork = new FakeUnitOfWork();
        var cacheService = new FakeCacheService();

        var handler = new CreateInvoiceCommandHandler(invoiceRepo, customerRepo, unitOfWork, cacheService, new FakeOrderRepository());
        var command = new CreateInvoiceCommand(
            CustomerId: 999,
            DueDate: FutureDueDate,
            Lines: [new("Item", 1, 10m)]);

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task CreateInvoiceCommandHandler_WithNonExistentOrderId_ThrowsNotFoundException()
    {
        // Arrange
        var customer = new Customer("ACME Corp", "billing@acme.com");
        var invoiceRepo = new FakeInvoiceRepository();
        var customerRepo = new FakeCustomerRepository(customer);
        var orderRepo = new FakeOrderRepository();
        var unitOfWork = new FakeUnitOfWork();
        var cacheService = new FakeCacheService();

        var handler = new CreateInvoiceCommandHandler(invoiceRepo, customerRepo, unitOfWork, cacheService, orderRepo);
        var command = new CreateInvoiceCommand(
            CustomerId: customer.Id,
            DueDate: FutureDueDate,
            Lines: [new("Item", 1, 10m)],
            OrderId: 999);

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task GenerateInvoiceCommandHandler_WithValidOrder_GeneratesInvoiceAndInvalidatesCache()
    {
        // Arrange
        var order = new Order(1, PaymentMethod.Cash, "123 Main St");
        order.AddLine(productId: 10, quantity: 2, unitPrice: 100m, discountPercentage: 10m);

        var invoiceRepo = new FakeInvoiceRepository();
        var orderRepo = new FakeOrderRepository(order);
        var unitOfWork = new FakeUnitOfWork();
        var cacheService = new FakeCacheService();

        var handler = new GenerateInvoiceCommandHandler(invoiceRepo, orderRepo, unitOfWork, cacheService);
        var command = new GenerateInvoiceCommand(order.Id, FutureDueDate);

        // Act
        var resultId = await handler.Handle(command, CancellationToken.None);

        // Assert
        invoiceRepo.Invoices.Should().HaveCount(1);
        var created = invoiceRepo.Invoices[0];
        created.OrderId.Should().Be(order.Id);
        created.CustomerId.Should().Be(order.CustomerId);
        created.InvoiceLines.Should().HaveCount(1);
        // (2 * 90) * 1.14 (14% Egypt VAT) = 205.20
        created.InvoiceLines.First().TaxRate.Should().Be(14m);
        created.TotalAmount.Amount.Should().Be(205.20m);
        unitOfWork.SaveCount.Should().Be(1);
        cacheService.RemovedPrefixes.Should().Contain("Finance:Invoices");
    }

    [Fact]
    public async Task GenerateInvoiceCommandHandler_WhenActiveInvoiceAlreadyExistsForOrder_ThrowsConflictException()
    {
        // Arrange
        var order = new Order(1, PaymentMethod.Cash, "123 Main St").WithId(7);
        order.AddLine(productId: 10, quantity: 1, unitPrice: 100m);

        var existingInvoice = new Invoice(order.Id, order.CustomerId, FutureDueDate).WithId(1);
        existingInvoice.AddLine("Item", 1, 100m, 14m);

        var invoiceRepo = new FakeInvoiceRepository(existingInvoice);
        var orderRepo = new FakeOrderRepository(order);
        var unitOfWork = new FakeUnitOfWork();
        var cacheService = new FakeCacheService();

        var handler = new GenerateInvoiceCommandHandler(invoiceRepo, orderRepo, unitOfWork, cacheService);

        // Act
        var act = () => handler.Handle(new GenerateInvoiceCommand(order.Id, FutureDueDate), CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<ConflictException>().WithMessage("*already exists*");
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task CreateInvoiceCommandHandler_WithCancelledOrder_ThrowsBusinessRuleValidationException()
    {
        // Arrange
        var customer = new Customer("ACME Corp", "billing@acme.com").WithId(1);
        var order = new Order(customer.Id, PaymentMethod.Cash, "123 Main St").WithId(5);
        order.Cancel();

        var handler = new CreateInvoiceCommandHandler(
            new FakeInvoiceRepository(),
            new FakeCustomerRepository(customer),
            new FakeUnitOfWork(),
            new FakeCacheService(),
            new FakeOrderRepository(order));

        var command = new CreateInvoiceCommand(
            CustomerId: customer.Id,
            DueDate: FutureDueDate,
            Lines: [new("Item", 1, 100m, 14m)],
            OrderId: order.Id);

        // Act & Assert
        await FluentActions.Invoking(() => handler.Handle(command, CancellationToken.None))
            .Should().ThrowAsync<BusinessRuleValidationException>()
            .WithMessage("*cancelled order*");
    }

    [Fact]
    public async Task CreateInvoiceCommandHandler_WhenActiveInvoiceAlreadyExistsForOrder_ThrowsConflictException()
    {
        // Arrange
        var customer = new Customer("ACME Corp", "billing@acme.com").WithId(1);
        var order = new Order(customer.Id, PaymentMethod.Cash, "123 Main St").WithId(5);
        var existingInvoice = new Invoice(order.Id, customer.Id, FutureDueDate).WithId(1);
        existingInvoice.AddLine("Item", 1, 100m, 14m);

        var handler = new CreateInvoiceCommandHandler(
            new FakeInvoiceRepository(existingInvoice),
            new FakeCustomerRepository(customer),
            new FakeUnitOfWork(),
            new FakeCacheService(),
            new FakeOrderRepository(order));

        var command = new CreateInvoiceCommand(
            CustomerId: customer.Id,
            DueDate: FutureDueDate,
            Lines: [new("Item", 1, 100m, 14m)],
            OrderId: order.Id);

        // Act & Assert
        await FluentActions.Invoking(() => handler.Handle(command, CancellationToken.None))
            .Should().ThrowAsync<ConflictException>()
            .WithMessage("*already exists*");
    }

    [Fact]
    public async Task GenerateInvoiceCommandHandler_WithCancelledOrder_ThrowsBusinessRuleValidationException()
    {
        // Arrange
        var order = new Order(1, PaymentMethod.Cash, "123 Main St");
        order.Cancel();

        var invoiceRepo = new FakeInvoiceRepository();
        var orderRepo = new FakeOrderRepository(order);
        var unitOfWork = new FakeUnitOfWork();
        var cacheService = new FakeCacheService();

        var handler = new GenerateInvoiceCommandHandler(invoiceRepo, orderRepo, unitOfWork, cacheService);
        var command = new GenerateInvoiceCommand(order.Id, FutureDueDate);

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<BusinessRuleValidationException>().WithMessage("*cancelled order*");
    }

    [Fact]
    public async Task SendInvoiceCommandHandler_WithDraftInvoice_TransitionsToSentAndInvalidatesCache()
    {
        // Arrange
        var invoice = new Invoice(1, 1, FutureDueDate);
        invoice.AddLine("Item", 1, 100m);

        var invoiceRepo = new FakeInvoiceRepository(invoice);
        var unitOfWork = new FakeUnitOfWork();
        var cacheService = new FakeCacheService();

        var handler = new SendInvoiceCommandHandler(invoiceRepo, unitOfWork, cacheService);
        var command = new SendInvoiceCommand(invoice.Id);

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.Should().BeTrue();
        invoice.Status.Should().Be(InvoiceStatus.Sent);
        unitOfWork.SaveCount.Should().Be(1);
        cacheService.RemovedKeys.Should().Contain($"Finance:Invoice:{invoice.Id}");
        cacheService.RemovedPrefixes.Should().Contain("Finance:Invoices");
    }

    [Fact]
    public async Task SendInvoiceCommandHandler_WithNonExistentInvoice_ReturnsFalse()
    {
        // Arrange
        var invoiceRepo = new FakeInvoiceRepository();
        var unitOfWork = new FakeUnitOfWork();
        var cacheService = new FakeCacheService();

        var handler = new SendInvoiceCommandHandler(invoiceRepo, unitOfWork, cacheService);
        var command = new SendInvoiceCommand(999);

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public async Task PayInvoiceCommandHandler_WithDraftInvoice_ThrowsBusinessRuleValidationException()
    {
        // Arrange
        var invoice = new Invoice(1, 1, FutureDueDate);
        invoice.AddLine("Item", 1, 100m);

        var invoiceRepo = new FakeInvoiceRepository(invoice);
        var unitOfWork = new FakeUnitOfWork();
        var cacheService = new FakeCacheService();

        var handler = new PayInvoiceCommandHandler(invoiceRepo, unitOfWork, cacheService);
        var command = new PayInvoiceCommand(invoice.Id);

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<BusinessRuleValidationException>().WithMessage("*Draft invoices must be sent before they can be marked as paid*");
    }

    [Fact]
    public async Task PayInvoiceCommandHandler_WithSentInvoice_PaysInvoiceAndInvalidatesCache()
    {
        // Arrange
        var invoice = new Invoice(1, 1, FutureDueDate);
        invoice.AddLine("Item", 1, 100m);
        invoice.Send();

        var invoiceRepo = new FakeInvoiceRepository(invoice);
        var unitOfWork = new FakeUnitOfWork();
        var cacheService = new FakeCacheService();

        var handler = new PayInvoiceCommandHandler(invoiceRepo, unitOfWork, cacheService);
        var command = new PayInvoiceCommand(invoice.Id);

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.Should().BeTrue();
        invoice.Status.Should().Be(InvoiceStatus.Paid);
        invoice.PaidAt.Should().NotBeNull();
        unitOfWork.SaveCount.Should().Be(1);
        cacheService.RemovedKeys.Should().Contain($"Finance:Invoice:{invoice.Id}");
        cacheService.RemovedPrefixes.Should().Contain("Finance:Invoices");
    }

    [Fact]
    public async Task PayInvoiceCommandHandler_WithAlreadyPaidInvoice_ThrowsBusinessRuleValidationException()
    {
        // Arrange
        var invoice = new Invoice(1, 1, FutureDueDate);
        invoice.AddLine("Item", 1, 100m);
        invoice.Send();
        invoice.Pay();

        var invoiceRepo = new FakeInvoiceRepository(invoice);
        var unitOfWork = new FakeUnitOfWork();
        var cacheService = new FakeCacheService();

        var handler = new PayInvoiceCommandHandler(invoiceRepo, unitOfWork, cacheService);
        var command = new PayInvoiceCommand(invoice.Id);

        // Act
        var act = () => handler.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<BusinessRuleValidationException>().WithMessage("*already paid*");
    }

    [Fact]
    public async Task PayInvoiceCommandHandler_WithNonExistentInvoice_ReturnsFalse()
    {
        // Arrange
        var invoiceRepo = new FakeInvoiceRepository();
        var unitOfWork = new FakeUnitOfWork();
        var cacheService = new FakeCacheService();

        var handler = new PayInvoiceCommandHandler(invoiceRepo, unitOfWork, cacheService);
        var command = new PayInvoiceCommand(999);

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public async Task UpdateInvoiceCommandHandler_WithDraftInvoice_UpdatesDueDate()
    {
        // Arrange
        var invoice = new Invoice(1, 1, FutureDueDate);
        var invoiceRepo = new FakeInvoiceRepository(invoice);
        var unitOfWork = new FakeUnitOfWork();
        var cacheService = new FakeCacheService();

        var newDueDate = FutureDueDate.AddDays(10);
        var handler = new UpdateInvoiceCommandHandler(invoiceRepo, unitOfWork, cacheService);
        var command = new UpdateInvoiceCommand(invoice.Id, newDueDate);

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.Should().BeTrue();
        invoice.DueDate.Should().Be(newDueDate);
        unitOfWork.SaveCount.Should().Be(1);
    }
}
