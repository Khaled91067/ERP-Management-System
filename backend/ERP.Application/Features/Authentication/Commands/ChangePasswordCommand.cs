namespace ERP.Application.Features.Authentication.Commands;

using MediatR;

public sealed record ChangePasswordCommand(string CurrentPassword, string NewPassword) : IRequest;
