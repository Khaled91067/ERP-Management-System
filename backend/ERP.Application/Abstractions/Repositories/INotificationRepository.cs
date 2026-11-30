namespace ERP.Application.Abstractions.Repositories;

using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Common.Models;
using ERP.Domain.Notifications;

public interface INotificationRepository
{
    Task<Notification?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    Task<PagedResult<Notification>> GetPagedForUserAsync(
        string userId,
        bool unreadOnly,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<int> GetUnreadCountAsync(string userId, CancellationToken cancellationToken = default);

    Task<int> MarkAllAsReadForUserAsync(string userId, CancellationToken cancellationToken = default);
}
