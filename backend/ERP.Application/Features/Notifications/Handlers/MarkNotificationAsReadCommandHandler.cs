namespace ERP.Application.Features.Notifications.Handlers;

using System;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions;
using ERP.Application.Abstractions.Common;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Exceptions;
using ERP.Application.Features.Notifications.Commands;

using MediatR;

public sealed class MarkNotificationAsReadCommandHandler(
    INotificationRepository notificationRepository,
    ICurrentUserService currentUserService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<MarkNotificationAsReadCommand, bool>
{
    public async Task<bool> Handle(MarkNotificationAsReadCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUserService.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            throw new UnauthorizedException("User is not authenticated.");

        var notification = await notificationRepository.GetByIdAsync(request.Id, cancellationToken);
        if (notification is null)
            return false;

        if (!string.Equals(notification.UserId, userId, StringComparison.OrdinalIgnoreCase))
            throw new ForbiddenException("You do not have permission to access this notification.");

        notification.MarkAsRead();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}
