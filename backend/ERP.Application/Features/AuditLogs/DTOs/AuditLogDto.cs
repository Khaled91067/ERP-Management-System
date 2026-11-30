namespace ERP.Application.Features.AuditLogs.DTOs;

using System;

public sealed record AuditLogDto(
    int Id,
    string? ActorId,
    string ActorName,
    string Action,
    string EntityType,
    string EntityId,
    string ChangesJson,
    DateTime OccurredAt);
