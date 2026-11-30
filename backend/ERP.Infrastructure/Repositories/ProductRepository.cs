namespace ERP.Infrastructure.Repositories;

using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Repositories;
using ERP.Domain.Catalog.Products;
using ERP.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

public sealed class ProductRepository : GenericRepository<Product>, IProductRepository
{
    public ProductRepository(AppDbContext context) : base(context)
    {
    }

    public Task<Product?> GetBySkuAsync(string sku, CancellationToken cancellationToken = default) =>
        _context.Products.FirstOrDefaultAsync(product => product.Sku == sku, cancellationToken);

    public Task<Product?> GetByIdWithCategoryAsync(int id, CancellationToken cancellationToken = default) =>
        _context.Products.Include(product => product.Category)
            .FirstOrDefaultAsync(product => product.Id == id, cancellationToken);

    public Task<Product?> GetByIdWithCategoryNoTrackingAsync(int id, CancellationToken cancellationToken = default) =>
        _context.Products
            .AsNoTracking()
            .Include(product => product.Category)
            .FirstOrDefaultAsync(product => product.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Product>> GetByIdsAsync(
        IEnumerable<int> ids,
        CancellationToken cancellationToken = default)
    {
        var idList = ids.Distinct().ToList();
        if (idList.Count == 0)
            return [];

        return await _context.Products
            .Where(product => idList.Contains(product.Id))
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> HasTransactionsAsync(int productId, CancellationToken cancellationToken = default)
    {
        return await _context.OrderLines.AnyAsync(line => line.ProductId == productId, cancellationToken)
            || await _context.PurchaseOrderLines.AnyAsync(line => line.ProductId == productId, cancellationToken);
    }
}
