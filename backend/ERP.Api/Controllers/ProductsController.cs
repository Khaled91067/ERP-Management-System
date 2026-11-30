namespace ERP.Api.Controllers;

using ERP.Application.Features.Catalog.Commands;
using ERP.Application.Features.Catalog.Queries;
using ERP.Domain.Identity.Permissions;
using ERP.Infrastructure.Authentication.Permissions;

using MediatR;

using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/products")]
public sealed class ProductsController(ISender sender) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Products.Read)]
    public async Task<IActionResult> GetAll(
        [FromQuery] int? categoryId,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await sender.Send(new GetProductsQuery(categoryId, search, page, pageSize), cancellationToken));

    [HttpGet("{id:int}")]
    [HasPermission(Permissions.Products.Read)]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
    {
        var product = await sender.Send(new GetProductByIdQuery(id), cancellationToken);
        return product is null ? NotFound() : Ok(product);
    }

    [HttpPost]
    [HasPermission(Permissions.Products.Write)]
    public async Task<IActionResult> Create(CreateProductCommand command, CancellationToken cancellationToken)
    {
        var id = await sender.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id }, new { id });
    }

    [HttpPut("{id:int}")]
    [HasPermission(Permissions.Products.Write)]
    public async Task<IActionResult> Update(int id, UpdateProductRequest request, CancellationToken cancellationToken)
    {
        var updated = await sender.Send(new UpdateProductCommand(
            id,
            request.Name,
            request.Sku,
            request.CategoryId,
            request.UnitPrice,
            request.CostPrice,
            request.ReorderLevel,
            request.RowVersion), cancellationToken);
        return updated ? NoContent() : NotFound();
    }

    [HttpDelete("{id:int}")]
    [HasPermission(Permissions.Products.Write)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var deleted = await sender.Send(new DeleteProductCommand(id), cancellationToken);
        return deleted ? NoContent() : NotFound();
    }

    [HttpPatch("{id:int}/stock")]
    [HasPermission(Permissions.Products.AdjustStock)]
    public async Task<IActionResult> AdjustStock(int id, [FromBody] AdjustStockRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AdjustStockCommand(id, request.QuantityChange), cancellationToken);
        return result ? NoContent() : NotFound();
    }
}

public sealed record UpdateProductRequest(
    string Name,
    string Sku,
    int CategoryId,
    decimal UnitPrice,
    decimal CostPrice,
    int ReorderLevel,
    string? RowVersion = null);

public sealed record AdjustStockRequest(int QuantityChange);
