namespace ERP.Domain.Notifications;

using System;

using ERP.Domain.Shared.Base;
using ERP.Domain.Shared.Exceptions;

public class Notification : BaseEntity
{
    public string UserId { get; private set; } = string.Empty;
    public NotificationType Type { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Message { get; private set; } = string.Empty;
    public string? ActionRoute { get; private set; }
    public string? ReferenceKey { get; private set; }
    public bool IsRead { get; private set; }
    public DateTime? ReadAt { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private Notification() { }

    public Notification(
        string userId,
        NotificationType type,
        string title,
        string message,
        string? actionRoute = null,
        string? referenceKey = null)
    {
        if (string.IsNullOrWhiteSpace(userId))
            throw new BusinessRuleValidationException("Notification user ID is required.");

        if (string.IsNullOrWhiteSpace(title))
            throw new BusinessRuleValidationException("Notification title is required.");

        if (string.IsNullOrWhiteSpace(message))
            throw new BusinessRuleValidationException("Notification message is required.");

        UserId = userId.Trim();
        Type = type;
        Title = title.Trim();
        Message = message.Trim();
        ActionRoute = string.IsNullOrWhiteSpace(actionRoute) ? null : actionRoute.Trim();
        ReferenceKey = string.IsNullOrWhiteSpace(referenceKey) ? null : referenceKey.Trim();
        IsRead = false;
        CreatedAt = DateTime.UtcNow;
    }

    public void MarkAsRead()
    {
        if (IsRead)
            return;

        IsRead = true;
        ReadAt = DateTime.UtcNow;
    }
}
