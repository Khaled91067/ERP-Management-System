namespace ERP.Application.Features.Notifications.Queries;

using MediatR;

public sealed record GetUnreadNotificationCountQuery : IRequest<int>;
