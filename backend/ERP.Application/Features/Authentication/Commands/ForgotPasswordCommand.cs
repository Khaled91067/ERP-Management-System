namespace ERP.Application.Features.Authentication.Commands;

using MediatR;

public sealed record ForgotPasswordCommand(string Email) : IRequest;
