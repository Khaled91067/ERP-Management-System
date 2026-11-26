namespace ERP.Application.Features.Authentication.Commands.Handlers;

using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions;
using ERP.Application.Abstractions.Authentication;
using ERP.Application.Abstractions.Common;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Exceptions;
using ERP.Application.Features.Authentication.Commands;

using MediatR;

public sealed class LogoutCommandHandler(
    IRefreshTokenRepository refreshTokenRepository,
    ITokenService tokenService,
    ICurrentUserService currentUserService,
    IUnitOfWork unitOfWork) :
    IRequestHandler<LogoutCommand>
{
    public async Task Handle(LogoutCommand request, CancellationToken cancellationToken)
    {
        var hasAuthenticatedUser = int.TryParse(currentUserService.UserId, out var currentUserId);
        if (!request.FromCookie && !hasAuthenticatedUser)
            throw new UnauthorizedException("User is not authenticated.");

        if (string.IsNullOrWhiteSpace(request.RefreshToken))
            return;

        var tokenHash = tokenService.HashRefreshToken(request.RefreshToken);
        var refreshToken = await refreshTokenRepository.GetByTokenHashAsync(tokenHash, cancellationToken);

        if (refreshToken is null)
            return;

        if (hasAuthenticatedUser && refreshToken.UserId != currentUserId)
            throw new ForbiddenException("You cannot revoke another user's refresh token.");

        if (refreshToken.IsActive)
        {
            refreshToken.Revoke();
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
    }
}
