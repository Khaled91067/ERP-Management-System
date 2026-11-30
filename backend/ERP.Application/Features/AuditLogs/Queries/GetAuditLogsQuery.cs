namespace ERP.Application.Features.AuditLogs.Queries;

using System;

using ERP.Application.Common.Models;
using ERP.Application.Features.AuditLogs.DTOs;

using MediatR;

public sealed record GetAuditLogsQuery(
    string? Actor = null,
    string? EntityType = null,
    string? EntityId = null,
    string? Action = null,
    DateTime? From = null,
    DateTime? To = null,
    int Page = 1,
    int PageSize = 20) : IRequest<PagedResult<AuditLogDto>>;
