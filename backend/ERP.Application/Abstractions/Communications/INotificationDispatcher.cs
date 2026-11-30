namespace ERP.Application.Abstractions.Communications;

using System.Threading;
using System.Threading.Tasks;

using ERP.Domain.Notifications;

public interface INotificationDispatcher
{
    Task NotifyUserAsync(
        string userId,
        NotificationType type,
        string title,
        string message,
        string? actionRoute = null,
        string? referenceKey = null,
        CancellationToken cancellationToken = default);

    Task NotifyUsersWithPermissionAsync(
        string permission,
        NotificationType type,
        string title,
        string message,
        string? actionRoute = null,
        string? referenceKey = null,
        CancellationToken cancellationToken = default);
}
