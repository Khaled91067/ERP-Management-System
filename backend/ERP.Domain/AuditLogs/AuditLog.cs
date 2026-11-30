namespace ERP.Domain.AuditLogs;

using System;

using ERP.Domain.Shared.Base;
using ERP.Domain.Shared.Exceptions;

public sealed class AuditLog : BaseEntity
{
    public string? ActorId { get; private set; }
    public string ActorName { get; private set; } = string.Empty;
    public string Action { get; private set; } = string.Empty;
    public string EntityType { get; private set; } = string.Empty;
    public string EntityId { get; private set; } = string.Empty;
    public string ChangesJson { get; private set; } = "{}";
    public DateTime OccurredAt { get; private set; }

    private AuditLog() { }

    private AuditLog(
        string? actorId,
        string actorName,
        string action,
        string entityType,
        string entityId,
        string changesJson,
        DateTime occurredAt)
    {
        ActorId = actorId;
        ActorName = actorName;
        Action = action;
        EntityType = entityType;
        EntityId = entityId;
        ChangesJson = changesJson;
        OccurredAt = occurredAt;
    }

    public static AuditLog Create(
        string? actorId,
        string? actorName,
        string action,
        string entityType,
        string entityId,
        string changesJson,
        DateTime? occurredAt = null)
    {
        if (string.IsNullOrWhiteSpace(action))
            throw new BusinessRuleValidationException("Audit action is required.");

        if (string.IsNullOrWhiteSpace(entityType))
            throw new BusinessRuleValidationException("Audit entity type is required.");

        if (string.IsNullOrWhiteSpace(entityId))
            throw new BusinessRuleValidationException("Audit entity ID is required.");

        var normalizedActorId = string.IsNullOrWhiteSpace(actorId) ? null : actorId.Trim();
        var normalizedActorName = string.IsNullOrWhiteSpace(actorName) ? "System" : actorName.Trim();
        var normalizedChanges = string.IsNullOrWhiteSpace(changesJson) ? "{}" : changesJson;

        return new AuditLog(
            normalizedActorId,
            normalizedActorName,
            action.Trim(),
            entityType.Trim(),
            entityId.Trim(),
            normalizedChanges,
            occurredAt ?? DateTime.UtcNow);
    }
}
