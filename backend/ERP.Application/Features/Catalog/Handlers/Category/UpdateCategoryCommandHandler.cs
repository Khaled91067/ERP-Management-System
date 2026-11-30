namespace ERP.Application.Features.Catalog.Handlers;

using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions;
using ERP.Application.Abstractions.Caching;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Caching;
using ERP.Application.Features.Catalog.Commands;
using ERP.Domain.Shared.Exceptions;

using MediatR;

public sealed class UpdateCategoryCommandHandler(
    ICategoryRepository categoryRepository,
    IUnitOfWork unitOfWork,
    ICacheService cacheService)
    : IRequestHandler<UpdateCategoryCommand, bool>
{
    public async Task<bool> Handle(UpdateCategoryCommand request, CancellationToken cancellationToken)
    {
        var category = await categoryRepository.GetByIdAsync(request.Id, cancellationToken);
        if (category is null) return false;

        var name = request.Name.Trim();
        var existing = await categoryRepository.GetByNameAsync(name, cancellationToken);
        if (existing is not null && existing.Id != category.Id)
            throw new ConflictException("A category with this name already exists.");

        category.UpdateName(request.Name);
        categoryRepository.Update(category);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await cacheService.RemoveAsync(CacheKeys.Catalog.CategoryById(category.Id), cancellationToken);
        await cacheService.RemoveByPrefixAsync(CacheKeys.Catalog.CategoriesPrefix(), cancellationToken);
        await cacheService.RemoveByPrefixAsync(CacheKeys.Catalog.ProductsPrefix(), cancellationToken);

        return true;
    }
}
