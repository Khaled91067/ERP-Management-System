namespace ERP.Application.Features.Finance.Handlers;

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Caching;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Caching;
using ERP.Application.Common.Models;
using ERP.Application.Common.Concurrency;
using ERP.Application.Features.Finance.Dtos;
using ERP.Application.Features.Finance.Queries;
using ERP.Domain.Sales.Invoices;

using MediatR;

using Microsoft.Extensions.Options;

public sealed class GetInvoicesQueryHandler : IRequestHandler<GetInvoicesQuery, PagedResult<InvoiceDto>>
{
    private readonly IInvoiceRepository _invoiceRepository;
    private readonly ICacheService _cacheService;
    private readonly IOptions<CacheSettings> _cacheSettings;

    public GetInvoicesQueryHandler(
        IInvoiceRepository invoiceRepository,
        ICacheService cacheService,
        IOptions<CacheSettings> cacheSettings)
    {
        _invoiceRepository = invoiceRepository;
        _cacheService = cacheService;
        _cacheSettings = cacheSettings;
    }

    public async Task<PagedResult<InvoiceDto>> Handle(GetInvoicesQuery request, CancellationToken cancellationToken)
    {
        var (page, pageSize) = PagedResult<InvoiceDto>.NormalizePaging(request.Page, request.PageSize);
        if (!string.IsNullOrWhiteSpace(request.Search) || page > 5)
        {
            return await FetchInvoicesAsync(request, page, pageSize, cancellationToken);
        }

        var custPart = request.CustomerId.HasValue ? request.CustomerId.Value.ToString() : "all";
        var statPart = !string.IsNullOrWhiteSpace(request.Status) ? request.Status.Trim().ToLowerInvariant() : "all";
        var cacheKey = CacheKeys.Finance.InvoicesList(custPart, statPart, "none", page, pageSize);
        var expiration = TimeSpan.FromMinutes(_cacheSettings.Value.PaginatedListExpirationMinutes);

        return await _cacheService.GetOrCreateAsync(
            cacheKey,
            ct => FetchInvoicesAsync(request, page, pageSize, ct),
            expiration,
            cancellationToken);
    }

    private async Task<PagedResult<InvoiceDto>> FetchInvoicesAsync(
        GetInvoicesQuery request,
        int page,
        int pageSize,
        CancellationToken ct)
    {
        var options = new QueryOptions<Invoice>
        {
            AsNoTracking = true,
            OrderBy = q => Queryable.OrderByDescending(q, i => i.InvoiceDate)
        };
        options.Includes.Add(i => i.Customer);

        if (request.CustomerId.HasValue)
        {
            options.Filters.Add(i => i.CustomerId == request.CustomerId.Value);
        }

        if (!string.IsNullOrWhiteSpace(request.Status) && Enum.TryParse<InvoiceStatus>(request.Status, true, out var statusEnum))
        {
            options.Filters.Add(i => i.Status == statusEnum);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            options.Filters.Add(i => i.Customer != null && i.Customer.Name.Contains(search));
        }

        var pagedInvoices = await _invoiceRepository.GetPagedAsync(options, page, pageSize, ct);

        return pagedInvoices.Map(invoice => new InvoiceDto(
            invoice.Id,
            invoice.OrderId,
            invoice.CustomerId,
            invoice.Customer?.Name ?? string.Empty,
            invoice.InvoiceDate,
            invoice.DueDate,
            invoice.Status.ToString(),
            invoice.TotalAmount.Amount,
            invoice.PaidAt,
            [],
            RowVersionHelper.Encode(invoice.RowVersion)));
    }
}
