namespace ERP.Domain.Tests.TestDoubles;

using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Repositories;
using ERP.Domain.Catalog.Categories;
using ERP.Domain.HR.Departments;
using ERP.Domain.Purchasing.PurchaseOrders;
using ERP.Domain.Sales.Customers;
using ERP.Domain.Sales.Invoices;
using ERP.Domain.Sales.Orders;

internal sealed class FakeInvoiceRepository : InMemoryRepository<Invoice>, IInvoiceRepository
{
    public FakeInvoiceRepository(params Invoice[] invoices) : base(invoices) { }

    public IReadOnlyList<Invoice> Invoices => Entities;

    public Task<Invoice?> GetByIdWithLinesAsync(int id, CancellationToken cancellationToken = default)
        => GetByIdAsync(id, cancellationToken);
}

internal sealed class FakeOrderRepository : InMemoryRepository<Order>, IOrderRepository
{
    public FakeOrderRepository(params Order[] orders) : base(orders) { }

    public IReadOnlyList<Order> Orders => Entities;
    public IReadOnlyList<Order> DeletedOrders => DeletedItems;

    public Task<Order?> GetByIdWithLinesAsync(int id, CancellationToken cancellationToken = default)
        => GetByIdAsync(id, cancellationToken);
}

internal sealed class FakePurchaseOrderRepository : InMemoryRepository<PurchaseOrder>, IPurchaseOrderRepository
{
    public FakePurchaseOrderRepository(params PurchaseOrder[] orders) : base(orders) { }

    public Task<PurchaseOrder?> GetByIdWithLinesAsync(int id, CancellationToken cancellationToken = default)
        => GetByIdAsync(id, cancellationToken);
}

internal sealed class FakeCustomerRepository : InMemoryRepository<Customer>, ICustomerRepository
{
    public bool HasOrdersOrInvoices { get; set; }

    public FakeCustomerRepository(params Customer[] customers) : base(customers) { }

    public Task<bool> HasOrdersOrInvoicesAsync(int customerId, CancellationToken cancellationToken = default)
        => Task.FromResult(HasOrdersOrInvoices);
}

internal sealed class FakeDepartmentRepository : InMemoryRepository<Department>, IDepartmentRepository
{
    public bool HasEmployees { get; set; }

    public FakeDepartmentRepository(params Department[] departments) : base(departments) { }

    public Task<bool> ExistsByNameAsync(string name, CancellationToken cancellationToken = default)
        => Task.FromResult(Items.Any(d => d.Name == name));

    public Task<bool> HasEmployeesAsync(int departmentId, CancellationToken cancellationToken = default)
        => Task.FromResult(HasEmployees);
}

internal sealed class FakeCategoryRepository : InMemoryRepository<Category>, ICategoryRepository
{
    public bool HasProducts { get; set; }

    public FakeCategoryRepository(params Category[] categories) : base(categories) { }

    public Task<Category?> GetByNameAsync(string name, CancellationToken cancellationToken = default)
        => Task.FromResult(Items.FirstOrDefault(c => c.Name == name));

    public Task<bool> HasProductsAsync(int categoryId, CancellationToken cancellationToken = default)
        => Task.FromResult(HasProducts);
}
