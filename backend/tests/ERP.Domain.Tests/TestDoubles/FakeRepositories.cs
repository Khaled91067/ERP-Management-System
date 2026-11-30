namespace ERP.Domain.Tests.TestDoubles;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Models;
using ERP.Application.Features.HR.Dtos;
using ERP.Domain.Catalog.Categories;
using ERP.Domain.Catalog.Products;
using ERP.Domain.HR.Departments;
using ERP.Domain.Purchasing.PurchaseOrders;
using ERP.Domain.Purchasing.Suppliers;
using ERP.Domain.Sales.Customers;
using ERP.Domain.Sales.Invoices;
using ERP.Domain.Sales.Orders;

internal sealed class FakeInvoiceRepository : InMemoryRepository<Invoice>, IInvoiceRepository
{
    public FakeInvoiceRepository(params Invoice[] invoices) : base(invoices) { }

    public IReadOnlyList<Invoice> Invoices => Entities;

    public Task<Invoice?> GetByIdWithLinesAsync(int id, CancellationToken cancellationToken = default)
        => GetByIdAsync(id, cancellationToken);

    public Task<Invoice?> GetByIdWithLinesNoTrackingAsync(int id, CancellationToken cancellationToken = default)
        => GetByIdAsync(id, cancellationToken);

    public Task<bool> ExistsNonCancelledForOrderAsync(int orderId, CancellationToken cancellationToken = default)
        => Task.FromResult(Items.Any(i => i.OrderId == orderId && i.Status != InvoiceStatus.Cancelled));

    public Task<IReadOnlyList<OverdueInvoiceResult>> MarkOverdueSentInvoicesAsync(DateTime utcNow, CancellationToken cancellationToken = default)
    {
        var todayUtc = utcNow.Date;
        var overdue = Items
            .Where(i => i.Status == InvoiceStatus.Sent && i.DueDate < todayUtc)
            .ToList();
        foreach (var invoice in overdue)
        {
            invoice.MarkAsOverdue();
        }

        IReadOnlyList<OverdueInvoiceResult> result = overdue
            .Select(i => new OverdueInvoiceResult(i.Id, i.CustomerId, i.TotalAmount.Amount, i.DueDate))
            .ToList();
        return Task.FromResult(result);
    }
}

internal sealed class FakeOrderRepository : InMemoryRepository<Order>, IOrderRepository
{
    public FakeOrderRepository(params Order[] orders) : base(orders) { }

    public IReadOnlyList<Order> Orders => Entities;
    public IReadOnlyList<Order> DeletedOrders => DeletedItems;

    public Task<Order?> GetByIdWithLinesAsync(int id, CancellationToken cancellationToken = default)
        => GetByIdAsync(id, cancellationToken);

    public Task<Order?> GetByIdWithLinesNoTrackingAsync(int id, CancellationToken cancellationToken = default)
        => GetByIdAsync(id, cancellationToken);
}

internal sealed class FakePurchaseOrderRepository : InMemoryRepository<PurchaseOrder>, IPurchaseOrderRepository
{
    public FakePurchaseOrderRepository(params PurchaseOrder[] orders) : base(orders) { }

    public Task<PurchaseOrder?> GetByIdWithLinesAsync(int id, CancellationToken cancellationToken = default)
        => GetByIdAsync(id, cancellationToken);

    public Task<PurchaseOrder?> GetByIdWithLinesNoTrackingAsync(int id, CancellationToken cancellationToken = default)
        => GetByIdAsync(id, cancellationToken);
}

internal sealed class FakeCustomerRepository : InMemoryRepository<Customer>, ICustomerRepository
{
    public bool HasOrdersOrInvoices { get; set; }

    public FakeCustomerRepository(params Customer[] customers) : base(customers) { }

    public Task<bool> HasOrdersOrInvoicesAsync(int customerId, CancellationToken cancellationToken = default)
        => Task.FromResult(HasOrdersOrInvoices);

    public Task<PagedResult<Customer>> GetPagedBySearchAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        IEnumerable<Customer> query = Items;
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x =>
                x.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Email.Value.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Phone.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.TaxId.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.City.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var list = query.OrderBy(c => c.Name).ThenBy(c => c.Id).ToList();
        return Task.FromResult(new PagedResult<Customer>(
            list.Skip((page - 1) * pageSize).Take(pageSize).ToList(),
            list.Count,
            page,
            pageSize));
    }
}

internal sealed class FakeSupplierRepository : InMemoryRepository<Supplier>, ISupplierRepository
{
    public bool HasPurchaseOrders { get; set; }

    public FakeSupplierRepository(params Supplier[] suppliers) : base(suppliers) { }

    public Task<bool> HasPurchaseOrdersAsync(int supplierId, CancellationToken cancellationToken = default)
        => Task.FromResult(HasPurchaseOrders);

    public Task<PagedResult<Supplier>> GetPagedBySearchAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        IEnumerable<Supplier> query = Items;
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(s =>
                s.CompanyName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                s.ContactName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                s.Email.Value.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var list = query.OrderBy(s => s.CompanyName).ThenBy(s => s.Id).ToList();
        return Task.FromResult(new PagedResult<Supplier>(
            list.Skip((page - 1) * pageSize).Take(pageSize).ToList(),
            list.Count,
            page,
            pageSize));
    }
}

internal sealed class FakeProductRepository : InMemoryRepository<Product>, IProductRepository
{
    public bool HasTransactions { get; set; }

    public FakeProductRepository(params Product[] products) : base(products) { }

    public Task<Product?> GetBySkuAsync(string sku, CancellationToken cancellationToken = default)
        => Task.FromResult(Items.FirstOrDefault(p => p.Sku == sku));

    public Task<Product?> GetByIdWithCategoryAsync(int id, CancellationToken cancellationToken = default)
        => GetByIdAsync(id, cancellationToken);

    public Task<Product?> GetByIdWithCategoryNoTrackingAsync(int id, CancellationToken cancellationToken = default)
        => GetByIdAsync(id, cancellationToken);

    public Task<IReadOnlyList<Product>> GetByIdsAsync(IEnumerable<int> ids, CancellationToken cancellationToken = default)
    {
        var set = ids.ToHashSet();
        IReadOnlyList<Product> result = Items.Where(p => set.Contains(p.Id)).ToList();
        return Task.FromResult(result);
    }

    public Task<bool> HasTransactionsAsync(int productId, CancellationToken cancellationToken = default)
        => Task.FromResult(HasTransactions);
}

internal sealed class FakeDepartmentRepository : InMemoryRepository<Department>, IDepartmentRepository
{
    public bool HasEmployees { get; set; }

    public FakeDepartmentRepository(params Department[] departments) : base(departments) { }

    public Task<bool> ExistsByNameAsync(string name, CancellationToken cancellationToken = default)
        => Task.FromResult(Items.Any(d => d.Name == name));

    public Task<bool> HasEmployeesAsync(int departmentId, CancellationToken cancellationToken = default)
        => Task.FromResult(HasEmployees);

    public Task<PagedResult<DepartmentDto>> GetPagedWithEmployeeCountAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        IEnumerable<Department> query = Items;
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(d => d.Name.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var list = query.OrderBy(d => d.Name).ThenBy(d => d.Id)
            .Select(d => new DepartmentDto(d.Id, d.Name, d.Employees.Count))
            .ToList();
        return Task.FromResult(new PagedResult<DepartmentDto>(
            list.Skip((page - 1) * pageSize).Take(pageSize).ToList(),
            list.Count,
            page,
            pageSize));
    }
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
