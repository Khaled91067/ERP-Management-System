namespace ERP.Application.Features.Authentication.Commands.Handlers;

using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions;
using ERP.Application.Abstractions.Authentication;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Features.Authentication.Commands;

using MediatR;

public sealed class ResetPasswordCommandHandler(
    IIdentityAuthService identityAuthService,
    IRefreshTokenRepository refreshTokenRepository,
    IUnitOfWork unitOfWork)
    : IRequestHandler<ResetPasswordCommand>
{
    public async Task Handle(ResetPasswordCommand request, CancellationToken cancellationToken)
    {
        var userId = await identityAuthService.ResetPasswordAsync(
            request.Email,
            request.Token,
            request.NewPassword,
            cancellationToken);

        await refreshTokenRepository.RevokeAllForUsersAsync([userId], cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
