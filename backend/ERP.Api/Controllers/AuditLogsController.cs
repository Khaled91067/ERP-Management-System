namespace ERP.Api.Controllers;

using System;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Features.AuditLogs.Queries;
using ERP.Domain.Identity.Permissions;
using ERP.Infrastructure.Authentication.Permissions;

using MediatR;

using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/audit-logs")]
public sealed class AuditLogsController(ISender sender) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.AuditLogs.Read)]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? actor = null,
        [FromQuery] string? entityType = null,
        [FromQuery] string? entityId = null,
        [FromQuery] string? action = null,
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(
            new GetAuditLogsQuery(actor, entityType, entityId, action, from, to, page, pageSize),
            cancellationToken);

        return Ok(result);
    }
}
