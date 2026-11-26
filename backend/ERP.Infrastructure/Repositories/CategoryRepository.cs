namespace ERP.Infrastructure.Repositories;

using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Repositories;
using ERP.Domain.Catalog.Categories;
using ERP.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

public sealed class CategoryRepository : GenericRepository<Category>, ICategoryRepository
{
    public CategoryRepository(AppDbContext context) : base(context)
    {
    }

    public Task<Category?> GetByNameAsync(string name, CancellationToken cancellationToken = default) =>
        _context.Categories.FirstOrDefaultAsync(category => category.Name == name, cancellationToken);

    public Task<bool> HasProductsAsync(int categoryId, CancellationToken cancellationToken = default) =>
        _context.Products.AnyAsync(product => product.CategoryId == categoryId, cancellationToken);
}
