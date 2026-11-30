namespace ERP.Application.Features.AuditLogs.Queries;

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Models;
using ERP.Application.Features.AuditLogs.DTOs;

using MediatR;

public sealed class GetAuditLogsQueryHandler(IAuditLogRepository auditLogRepository)
    : IRequestHandler<GetAuditLogsQuery, PagedResult<AuditLogDto>>
{
    public async Task<PagedResult<AuditLogDto>> Handle(
        GetAuditLogsQuery request,
        CancellationToken cancellationToken)
    {
        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        var paged = await auditLogRepository.GetPagedAsync(
            request.Actor,
            request.EntityType,
            request.EntityId,
            request.Action,
            request.From,
            request.To,
            page,
            pageSize,
            cancellationToken);

        var items = paged.Items
            .Select(a => new AuditLogDto(
                a.Id,
                a.ActorId,
                a.ActorName,
                a.Action,
                a.EntityType,
                a.EntityId,
                a.ChangesJson,
                a.OccurredAt))
            .ToList();

        return new PagedResult<AuditLogDto>(items, paged.TotalCount, paged.Page, paged.PageSize);
    }
}
