namespace ERP.Application.Abstractions.Documents;

using ERP.Domain.Sales.Invoices;

public interface IInvoicePdfGenerator
{
    byte[] Generate(Invoice invoice);
}
