namespace ERP.Application.Features.Notifications.Handlers;

using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions;
using ERP.Application.Abstractions.Common;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Exceptions;
using ERP.Application.Features.Notifications.Commands;

using MediatR;

public sealed class MarkAllNotificationsAsReadCommandHandler(
    INotificationRepository notificationRepository,
    ICurrentUserService currentUserService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<MarkAllNotificationsAsReadCommand, int>
{
    public async Task<int> Handle(MarkAllNotificationsAsReadCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUserService.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            throw new UnauthorizedException("User is not authenticated.");

        var count = await notificationRepository.MarkAllAsReadForUserAsync(userId, cancellationToken);
        if (count > 0)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return count;
    }
}
