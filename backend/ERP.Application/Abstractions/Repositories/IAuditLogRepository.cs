namespace ERP.Application.Abstractions.Repositories;

using System;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Common.Models;
using ERP.Domain.AuditLogs;

public interface IAuditLogRepository
{
    Task<PagedResult<AuditLog>> GetPagedAsync(
        string? actor,
        string? entityType,
        string? entityId,
        string? action,
        DateTime? from,
        DateTime? to,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}
