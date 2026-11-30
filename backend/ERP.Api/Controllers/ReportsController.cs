namespace ERP.Api.Controllers;

using System;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Features.Reports.Queries;
using ERP.Domain.Identity.Permissions;
using ERP.Domain.Sales.Invoices;
using ERP.Infrastructure.Authentication.Permissions;

using MediatR;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/reports")]
public sealed class ReportsController(ISender sender) : ControllerBase
{
    [HttpGet("dashboard")]
    [Authorize]
    public async Task<IActionResult> GetDashboardSummary(CancellationToken cancellationToken = default)
        => Ok(await sender.Send(new GetDashboardSummaryQuery(), cancellationToken));

    [HttpGet("sales")]
    [HasPermission(Permissions.Reports.Read)]
    public async Task<IActionResult> GetSalesReport(
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        [FromQuery] string groupBy = "month",
        CancellationToken cancellationToken = default)
        => Ok(await sender.Send(new GetSalesReportQuery(from, to, groupBy), cancellationToken));

    [HttpGet("inventory")]
    [HasPermission(Permissions.Reports.Read)]
    public async Task<IActionResult> GetInventoryReport(
        [FromQuery] int? categoryId = null,
        [FromQuery] bool lowStockOnly = false,
        CancellationToken cancellationToken = default)
        => Ok(await sender.Send(new GetInventoryReportQuery(categoryId, lowStockOnly), cancellationToken));

    [HttpGet("invoices")]
    [HasPermission(Permissions.Reports.Read)]
    public async Task<IActionResult> GetInvoicesReport(
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        [FromQuery] InvoiceStatus? status = null,
        CancellationToken cancellationToken = default)
        => Ok(await sender.Send(new GetInvoicesReportQuery(from, to, status), cancellationToken));

    [HttpGet("{reportType}/export")]
    [HasPermission(Permissions.Reports.Read)]
    public async Task<IActionResult> ExportCsv(
        string reportType,
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        [FromQuery] string groupBy = "month",
        [FromQuery] int? categoryId = null,
        [FromQuery] bool lowStockOnly = false,
        [FromQuery] InvoiceStatus? status = null,
        CancellationToken cancellationToken = default)
    {
        var export = await sender.Send(
            new ExportReportCsvQuery(reportType, from, to, groupBy, categoryId, lowStockOnly, status),
            cancellationToken);

        return File(export.Content, export.ContentType, export.FileName);
    }
}
