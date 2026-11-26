namespace ERP.Application.Features.Authentication.Commands;

using MediatR;

public sealed record ResetPasswordCommand(string Email, string Token, string NewPassword) : IRequest;
