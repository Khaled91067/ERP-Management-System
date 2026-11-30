namespace ERP.Application.Features.Notifications.Handlers;

using System;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Common;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Exceptions;
using ERP.Application.Common.Models;
using ERP.Application.Features.Notifications.DTOs;
using ERP.Application.Features.Notifications.Queries;

using MediatR;

public sealed class GetMyNotificationsQueryHandler(
    INotificationRepository notificationRepository,
    ICurrentUserService currentUserService)
    : IRequestHandler<GetMyNotificationsQuery, PagedResult<NotificationDto>>
{
    public async Task<PagedResult<NotificationDto>> Handle(
        GetMyNotificationsQuery request,
        CancellationToken cancellationToken)
    {
        var userId = currentUserService.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            throw new UnauthorizedException("User is not authenticated.");

        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 50);

        var paged = await notificationRepository.GetPagedForUserAsync(
            userId,
            request.UnreadOnly,
            page,
            pageSize,
            cancellationToken);

        return paged.Map(n => new NotificationDto(
            n.Id,
            n.Type.ToString(),
            n.Title,
            n.Message,
            n.ActionRoute,
            n.ReferenceKey,
            n.IsRead,
            n.ReadAt,
            n.CreatedAt));
    }
}
