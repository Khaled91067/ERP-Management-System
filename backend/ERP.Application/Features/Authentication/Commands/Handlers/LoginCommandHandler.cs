namespace ERP.Application.Features.Authentication.Commands.Handlers;

using System;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions;
using ERP.Application.Abstractions.Authentication;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Features.Authentication.Commands;
using ERP.Application.Features.Authentication.DTOs;
using ERP.Domain.Identity.Users;

using MediatR;

public sealed class LoginCommandHandler : IRequestHandler<LoginCommand, TokenResponse>
{
    private readonly IIdentityAuthService _identityAuthService;
    private readonly ITokenService _tokenService;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IRefreshTokenRepository _refreshTokenRepository;

    public LoginCommandHandler(
        IIdentityAuthService identityAuthService,
        ITokenService tokenService,
        IUnitOfWork unitOfWork,
        IRefreshTokenRepository refreshTokenRepository)
    {
        _identityAuthService = identityAuthService;
        _tokenService = tokenService;
        _unitOfWork = unitOfWork;
        _refreshTokenRepository = refreshTokenRepository;
    }

    public async Task<TokenResponse> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var userId = await _identityAuthService.AuthenticateAsync(request.Email, request.Password, cancellationToken);

        var accessToken = await _tokenService.GenerateTokenAsync(userId, cancellationToken);
        var refreshToken = _tokenService.GenerateRefreshToken();
        var refreshTokenHash = _tokenService.HashRefreshToken(refreshToken);

        await _refreshTokenRepository.AddAsync(
            new RefreshToken(refreshTokenHash, userId, DateTime.UtcNow.AddDays(7), Guid.NewGuid()),
            cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var userProfile = await _identityAuthService.GetCurrentUserProfileAsync(userId, cancellationToken);
        return new TokenResponse(accessToken, refreshToken, userProfile);
    }
}
