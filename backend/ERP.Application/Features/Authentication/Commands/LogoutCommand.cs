
namespace ERP.Application.Features.Authentication.Commands
{
    using MediatR;

    public sealed record LogoutCommand(string RefreshToken, bool FromCookie = false) : IRequest;
}
