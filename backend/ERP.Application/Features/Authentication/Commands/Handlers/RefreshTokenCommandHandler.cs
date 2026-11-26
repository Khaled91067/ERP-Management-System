namespace ERP.Application.Features.Authentication.Commands.Handlers;

using System;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions;
using ERP.Application.Abstractions.Authentication;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Exceptions;
using ERP.Application.Features.Authentication.Commands;
using ERP.Application.Features.Authentication.DTOs;
using ERP.Domain.Identity.Users;

using MediatR;

public sealed class RefreshTokenCommandHandler(
    IRefreshTokenRepository refreshTokenRepository,
    IIdentityAuthService identityAuthService,
    ITokenService tokenService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<RefreshTokenCommand, TokenResponse>
{
    public async Task<TokenResponse> Handle(RefreshTokenCommand request, CancellationToken cancellationToken)
    {
        var tokenHash = tokenService.HashRefreshToken(request.RefreshToken);
        var refreshToken = await refreshTokenRepository.GetByTokenHashAsync(tokenHash, cancellationToken);

        if (refreshToken is null)
            throw new UnauthorizedException();

        if (refreshToken.RevokedAt is not null)
        {
            await refreshTokenRepository.RevokeFamilyAsync(refreshToken.TokenFamilyId, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            throw new UnauthorizedException("Refresh token reuse detected. Session has been revoked.");
        }

        if (refreshToken.ExpiresAt <= DateTime.UtcNow)
            throw new UnauthorizedException();

        if (!await identityAuthService.IsActiveUserAsync(refreshToken.UserId, cancellationToken))
            throw new UnauthorizedException();

        var accessToken = await tokenService.GenerateTokenAsync(refreshToken.UserId, cancellationToken);

        var newRefreshToken = tokenService.GenerateRefreshToken();
        var newRefreshTokenHash = tokenService.HashRefreshToken(newRefreshToken);

        refreshToken.Revoke(newRefreshTokenHash);

        await refreshTokenRepository.AddAsync(
            new RefreshToken(
                newRefreshTokenHash,
                refreshToken.UserId,
                DateTime.UtcNow.AddDays(7),
                refreshToken.TokenFamilyId),
            cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var userProfile = await identityAuthService.GetCurrentUserProfileAsync(refreshToken.UserId, cancellationToken);
        return new TokenResponse(accessToken, newRefreshToken, userProfile);
    }
}
