namespace ERP.Infrastructure.Services;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Communications;
using ERP.Domain.Identity.Roles;
using ERP.Domain.Notifications;
using ERP.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

public sealed class NotificationDispatcher : INotificationDispatcher
{
    private readonly AppDbContext _context;
    private readonly ILogger<NotificationDispatcher> _logger;

    public NotificationDispatcher(
        AppDbContext context,
        ILogger<NotificationDispatcher> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task NotifyUserAsync(
        string userId,
        NotificationType type,
        string title,
        string message,
        string? actionRoute = null,
        string? referenceKey = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return;
        }

        try
        {
            var normalizedUserId = userId.Trim();
            if (!string.IsNullOrWhiteSpace(referenceKey))
            {
                var trimmedKey = referenceKey.Trim();
                var exists = await _context.Notifications.AnyAsync(
                    n => n.UserId == normalizedUserId && !n.IsRead && n.ReferenceKey == trimmedKey,
                    cancellationToken);

                if (exists)
                {
                    return;
                }
            }

            _context.Notifications.Add(new Notification(
                normalizedUserId,
                type,
                title,
                message,
                actionRoute,
                referenceKey));

            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(
                ex,
                "Failed to dispatch {NotificationType} notification to user {UserId} (ref: {ReferenceKey}).",
                type,
                userId,
                referenceKey);
        }
    }

    public async Task NotifyUsersWithPermissionAsync(
        string permission,
        NotificationType type,
        string title,
        string message,
        string? actionRoute = null,
        string? referenceKey = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(permission))
        {
            return;
        }

        try
        {
            var roles = await _context.Roles
                .AsNoTracking()
                .ToListAsync(cancellationToken);

            var matchingRoleIds = roles
                .Where(r =>
                    string.Equals(r.Name, RoleConstants.Administrator, StringComparison.OrdinalIgnoreCase) ||
                    r.GetPermissions().Contains(permission, StringComparer.OrdinalIgnoreCase))
                .Select(r => r.Id)
                .ToList();

            if (matchingRoleIds.Count == 0)
            {
                return;
            }

            var targetUserIds = await (
                from u in _context.Users.AsNoTracking()
                join ur in _context.UserRoles on u.Id equals ur.UserId
                where u.IsActive && !u.IsDeleted && matchingRoleIds.Contains(ur.RoleId)
                select u.Id)
                .Distinct()
                .ToListAsync(cancellationToken);

            if (targetUserIds.Count == 0)
            {
                return;
            }

            var targetUserIdStrings = targetUserIds.Select(id => id.ToString()).ToList();

            HashSet<string> existingUserIds = [];
            if (!string.IsNullOrWhiteSpace(referenceKey))
            {
                var trimmedKey = referenceKey.Trim();
                var alreadyNotified = await _context.Notifications
                    .AsNoTracking()
                    .Where(n => targetUserIdStrings.Contains(n.UserId) && !n.IsRead && n.ReferenceKey == trimmedKey)
                    .Select(n => n.UserId)
                    .ToListAsync(cancellationToken);

                existingUserIds = alreadyNotified.ToHashSet(StringComparer.OrdinalIgnoreCase);
            }

            var added = 0;
            foreach (var uid in targetUserIdStrings)
            {
                if (existingUserIds.Contains(uid))
                {
                    continue;
                }

                _context.Notifications.Add(new Notification(
                    uid,
                    type,
                    title,
                    message,
                    actionRoute,
                    referenceKey));
                added++;
            }

            if (added > 0)
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(
                ex,
                "Failed to dispatch {NotificationType} notifications for permission {Permission} (ref: {ReferenceKey}).",
                type,
                permission,
                referenceKey);
        }
    }
}
