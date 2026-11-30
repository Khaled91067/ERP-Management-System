namespace ERP.Application.Features.Finance.Handlers;

using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Documents;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Features.Finance.Queries;
using ERP.Domain.Shared.Exceptions;

using MediatR;

public sealed class GetInvoicePdfQueryHandler : IRequestHandler<GetInvoicePdfQuery, byte[]>
{
    private readonly IInvoiceRepository _invoiceRepository;
    private readonly IInvoicePdfGenerator _invoicePdfGenerator;

    public GetInvoicePdfQueryHandler(
        IInvoiceRepository invoiceRepository,
        IInvoicePdfGenerator invoicePdfGenerator)
    {
        _invoiceRepository = invoiceRepository;
        _invoicePdfGenerator = invoicePdfGenerator;
    }

    public async Task<byte[]> Handle(GetInvoicePdfQuery request, CancellationToken cancellationToken)
    {
        var invoice = await _invoiceRepository.GetByIdWithLinesNoTrackingAsync(request.Id, cancellationToken);

        if (invoice is null)
            throw new NotFoundException("Invoice", request.Id);

        return _invoicePdfGenerator.Generate(invoice);
    }
}
