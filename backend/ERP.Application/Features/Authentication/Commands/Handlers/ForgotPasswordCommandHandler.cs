namespace ERP.Application.Features.Authentication.Commands.Handlers;

using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Authentication;
using ERP.Application.Abstractions.Communications;
using ERP.Application.Features.Authentication.Commands;

using MediatR;

public sealed class ForgotPasswordCommandHandler(
    IIdentityAuthService identityAuthService,
    IEmailSender emailSender)
    : IRequestHandler<ForgotPasswordCommand>
{
    public async Task Handle(ForgotPasswordCommand request, CancellationToken cancellationToken)
    {
        var tokenInfo = await identityAuthService.GeneratePasswordResetTokenAsync(request.Email, cancellationToken);
        if (tokenInfo is null)
            return;

        await emailSender.SendAsync(
            tokenInfo.Value.Email,
            "Password Reset Request",
            $"Use the following token to reset your password: {tokenInfo.Value.ResetToken}",
            cancellationToken);
    }
}
