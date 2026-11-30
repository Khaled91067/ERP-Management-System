namespace ERP.Infrastructure.Persistence;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

using ERP.Domain.AuditLogs;
using ERP.Domain.Identity.Users;
using ERP.Domain.Notifications;
using ERP.Domain.Shared.Abstractions;
using ERP.Domain.Shared.Base;
using ERP.Domain.Shared.ValueObjects;
using ERP.Domain.Webhooks;
using ERP.Infrastructure.Identity;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

internal sealed class PendingAuditEntry
{
    public EntityEntry Entry { get; }
    public string? ActorId { get; }
    public string ActorName { get; }
    public string Action { get; }
    public string EntityType { get; }
    public Dictionary<string, AuditFieldDiff> Changes { get; }
    public DateTime OccurredAt { get; }
    public bool HasTemporaryKey { get; }
    public string ResolvedEntityId { get; }

    public PendingAuditEntry(
        EntityEntry entry,
        string? actorId,
        string actorName,
        string action,
        string entityType,
        Dictionary<string, AuditFieldDiff> changes,
        DateTime occurredAt,
        bool hasTemporaryKey,
        string resolvedEntityId)
    {
        Entry = entry;
        ActorId = actorId;
        ActorName = actorName;
        Action = action;
        EntityType = entityType;
        Changes = changes;
        OccurredAt = occurredAt;
        HasTemporaryKey = hasTemporaryKey;
        ResolvedEntityId = resolvedEntityId;
    }

    public AuditLog ToAuditLog()
    {
        var entityId = HasTemporaryKey
            ? AuditTrailBuilder.ResolveEntityId(Entry)
            : ResolvedEntityId;

        var changesJson = JsonSerializer.Serialize(Changes, AuditTrailBuilder.JsonOptions);

        return AuditLog.Create(
            ActorId,
            ActorName,
            Action,
            EntityType,
            entityId,
            changesJson,
            OccurredAt);
    }
}

internal sealed class AuditFieldDiff
{
    public object? Old { get; init; }
    public object? New { get; init; }
}

internal static class AuditTrailBuilder
{
    private const string RedactedValue = "[REDACTED]";

    internal static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    private static readonly HashSet<string> ExcludedProperties = new(StringComparer.OrdinalIgnoreCase)
    {
        "RowVersion",
        "ConcurrencyStamp"
    };

    private static readonly HashSet<string> AuditStampProperties = new(StringComparer.OrdinalIgnoreCase)
    {
        nameof(IAuditable.LastModifiedAt),
        nameof(IAuditable.LastModifiedBy)
    };

    private static readonly string[] RedactedPropertySubstrings =
    [
        "PasswordHash",
        "SecurityStamp",
        "TokenHash",
        "Password",
        "EncryptedSecret",
        "Secret"
    ];

    public static List<PendingAuditEntry> CaptureEntries(
        ChangeTracker changeTracker,
        string? actorId,
        string? actorName)
    {
        var normalizedActorId = string.IsNullOrWhiteSpace(actorId) ? null : actorId.Trim();
        var normalizedActorName = !string.IsNullOrWhiteSpace(actorName)
            ? actorName.Trim()
            : (!string.IsNullOrWhiteSpace(normalizedActorId) ? normalizedActorId : "System");

        var occurredAt = DateTime.UtcNow;
        var pending = new List<PendingAuditEntry>();

        foreach (var entry in changeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
                continue;

            if (!ShouldAudit(entry.Entity))
                continue;

            var entityType = ResolveEntityType(entry);
            var changes = new Dictionary<string, AuditFieldDiff>(StringComparer.Ordinal);
            string action;

            switch (entry.State)
            {
                case EntityState.Added:
                    action = AuditActions.Created;
                    CaptureAddedProperties(entry, changes);
                    break;

                case EntityState.Deleted:
                    action = AuditActions.Deleted;
                    CaptureDeletedProperties(entry, changes);
                    break;

                case EntityState.Modified:
                    action = IsSoftDeleteTransition(entry)
                        ? AuditActions.SoftDeleted
                        : AuditActions.Updated;
                    CaptureModifiedProperties(entry, changes);
                    if (changes.Count == 0 ||
                        (action == AuditActions.Updated && changes.Keys.All(k => AuditStampProperties.Contains(k))))
                    {
                        continue;
                    }
                    break;

                default:
                    continue;
            }

            if (changes.Count == 0)
                continue;

            var keyProperties = entry.Properties.Where(p => p.Metadata.IsPrimaryKey()).ToList();
            var hasTemporaryKey = entry.State == EntityState.Added &&
                                  keyProperties.Any(p => p.IsTemporary || IsDefaultKeyValue(p.CurrentValue));

            var resolvedEntityId = hasTemporaryKey ? string.Empty : ResolveEntityId(entry);

            pending.Add(new PendingAuditEntry(
                entry,
                normalizedActorId,
                normalizedActorName,
                action,
                entityType,
                changes,
                occurredAt,
                hasTemporaryKey,
                resolvedEntityId));
        }

        return pending;
    }

    internal static string ResolveEntityId(EntityEntry entry)
    {
        var keyParts = entry.Properties
            .Where(p => p.Metadata.IsPrimaryKey())
            .Select(p => p.CurrentValue?.ToString() ?? p.OriginalValue?.ToString() ?? string.Empty)
            .Where(v => !string.IsNullOrEmpty(v))
            .ToList();

        return keyParts.Count > 0 ? string.Join(",", keyParts) : "unknown";
    }

    private static bool ShouldAudit(object entity)
    {
        if (entity is AuditLog or RefreshToken or Notification or WebhookDelivery)
            return false;

        return entity is BaseEntity or ApplicationUser or ApplicationRole;
    }

    private static string ResolveEntityType(EntityEntry entry)
    {
        if (entry.Entity is ApplicationUser)
            return "User";

        if (entry.Entity is ApplicationRole)
            return "Role";

        return entry.Metadata.ClrType.Name;
    }

    private static bool IsSoftDeleteTransition(EntityEntry entry)
    {
        if (entry.Entity is not ISoftDeletable)
            return false;

        var isDeletedProp = entry.Properties
            .FirstOrDefault(p => p.Metadata.Name == nameof(ISoftDeletable.IsDeleted));

        return isDeletedProp is not null &&
               isDeletedProp.IsModified &&
               isDeletedProp.OriginalValue is false &&
               isDeletedProp.CurrentValue is true;
    }

    private static void CaptureAddedProperties(EntityEntry entry, Dictionary<string, AuditFieldDiff> changes)
    {
        foreach (var property in entry.Properties)
        {
            var name = property.Metadata.Name;
            if (ExcludedProperties.Contains(name))
                continue;

            if (property.Metadata.IsPrimaryKey() && (property.IsTemporary || IsDefaultKeyValue(property.CurrentValue)))
                continue;

            var value = FormatValue(name, property.CurrentValue);
            if (value is null)
                continue;

            changes[name] = new AuditFieldDiff { New = value };
        }
    }

    private static void CaptureDeletedProperties(EntityEntry entry, Dictionary<string, AuditFieldDiff> changes)
    {
        foreach (var property in entry.Properties)
        {
            var name = property.Metadata.Name;
            if (ExcludedProperties.Contains(name))
                continue;

            var value = FormatValue(name, property.OriginalValue);
            if (value is null)
                continue;

            changes[name] = new AuditFieldDiff { Old = value };
        }
    }

    private static void CaptureModifiedProperties(EntityEntry entry, Dictionary<string, AuditFieldDiff> changes)
    {
        foreach (var property in entry.Properties)
        {
            var name = property.Metadata.Name;
            if (ExcludedProperties.Contains(name) || !property.IsModified)
                continue;

            if (ValuesAreEqual(property.OriginalValue, property.CurrentValue))
                continue;

            changes[name] = new AuditFieldDiff
            {
                Old = FormatValue(name, property.OriginalValue),
                New = FormatValue(name, property.CurrentValue)
            };
        }
    }

    private static bool IsSensitiveProperty(string propertyName)
    {
        foreach (var keyword in RedactedPropertySubstrings)
        {
            if (propertyName.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static object? FormatValue(string propertyName, object? value)
    {
        if (value is null)
            return null;

        if (IsSensitiveProperty(propertyName))
            return RedactedValue;

        return value switch
        {
            Money money => money.Amount,
            Email email => email.Value,
            Enum enumValue => enumValue.ToString(),
            byte[] => RedactedValue,
            _ => value
        };
    }

    private static bool ValuesAreEqual(object? original, object? current)
    {
        if (ReferenceEquals(original, current))
            return true;

        if (original is null || current is null)
            return false;

        if (original is byte[] a && current is byte[] b)
            return a.AsSpan().SequenceEqual(b);

        return Equals(original, current);
    }

    private static bool IsDefaultKeyValue(object? value) => value switch
    {
        null => true,
        int i => i <= 0,
        long l => l <= 0,
        Guid g => g == Guid.Empty,
        string s => string.IsNullOrWhiteSpace(s),
        _ => false
    };
}
