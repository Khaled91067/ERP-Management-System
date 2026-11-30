namespace ERP.Application.Features.Notifications.Commands;

using MediatR;

public sealed record MarkNotificationAsReadCommand(int Id) : IRequest<bool>;
