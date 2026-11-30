namespace ERP.Application.Features.Notifications.Queries;

using ERP.Application.Common.Models;
using ERP.Application.Features.Notifications.DTOs;

using MediatR;

public sealed record GetMyNotificationsQuery(
    bool UnreadOnly = false,
    int Page = 1,
    int PageSize = 20) : IRequest<PagedResult<NotificationDto>>;
