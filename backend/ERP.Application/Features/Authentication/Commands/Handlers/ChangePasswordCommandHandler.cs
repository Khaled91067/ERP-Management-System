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

public sealed class ChangePasswordCommandHandler(
    IIdentityAuthService identityAuthService,
    IRefreshTokenRepository refreshTokenRepository,
    ICurrentUserService currentUserService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<ChangePasswordCommand>
{
    public async Task Handle(ChangePasswordCommand request, CancellationToken cancellationToken)
    {
        if (!int.TryParse(currentUserService.UserId, out var userId))
            throw new UnauthorizedException("User is not authenticated.");

        await identityAuthService.ChangePasswordAsync(userId, request.CurrentPassword, request.NewPassword, cancellationToken);

        await refreshTokenRepository.RevokeAllForUsersAsync([userId], cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
