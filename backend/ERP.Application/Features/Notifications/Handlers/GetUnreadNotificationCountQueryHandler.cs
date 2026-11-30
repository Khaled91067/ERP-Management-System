namespace ERP.Application.Features.Notifications.Handlers;

using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Common;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Exceptions;
using ERP.Application.Features.Notifications.Queries;

using MediatR;

public sealed class GetUnreadNotificationCountQueryHandler(
    INotificationRepository notificationRepository,
    ICurrentUserService currentUserService)
    : IRequestHandler<GetUnreadNotificationCountQuery, int>
{
    public Task<int> Handle(GetUnreadNotificationCountQuery request, CancellationToken cancellationToken)
    {
        var userId = currentUserService.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            throw new UnauthorizedException("User is not authenticated.");

        return notificationRepository.GetUnreadCountAsync(userId, cancellationToken);
    }
}
