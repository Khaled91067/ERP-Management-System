namespace ERP.Application.Features.Notifications.Commands;

using MediatR;

public sealed record MarkAllNotificationsAsReadCommand : IRequest<int>;
