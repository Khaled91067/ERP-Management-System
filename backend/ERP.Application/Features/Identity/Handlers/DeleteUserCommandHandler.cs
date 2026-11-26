namespace ERP.Application.Features.Identity.Handlers;

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions;
using ERP.Application.Abstractions.Common;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Exceptions;
using ERP.Application.Features.Identity.Commands;
using ERP.Domain.Identity.Roles;
using ERP.Domain.Shared.Exceptions;

using MediatR;

public sealed class DeleteUserCommandHandler(
    IUserRepository userRepository,
    IRefreshTokenRepository refreshTokenRepository,
    ICurrentUserService currentUserService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<DeleteUserCommand, bool>
{
    public async Task<bool> Handle(DeleteUserCommand request, CancellationToken cancellationToken)
    {
        if (currentUserService.UserId == request.Id.ToString())
            throw new BusinessRuleValidationException("You cannot delete your own account.");

        var targetRoles = await userRepository.GetRoleNamesAsync(request.Id, cancellationToken);
        if (targetRoles.Any(r => r.Equals(RoleConstants.Administrator, StringComparison.OrdinalIgnoreCase)))
        {
            if (!currentUserService.IsInRole(RoleConstants.Administrator))
                throw new ForbiddenException("Only an Administrator can delete an Administrator account.");

            if (await userRepository.CountActiveUsersInRoleAsync(RoleConstants.Administrator, cancellationToken) <= 1)
                throw new BusinessRuleValidationException("Cannot delete the last active Administrator.");
        }

        var deleted = await userRepository.SoftDeleteAsync(request.Id, cancellationToken);
        if (!deleted)
            return false;

        await refreshTokenRepository.RevokeAllForUsersAsync([request.Id], cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}
