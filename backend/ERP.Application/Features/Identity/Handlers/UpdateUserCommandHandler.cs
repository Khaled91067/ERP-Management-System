namespace ERP.Application.Features.Identity.Handlers;

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Common;
using ERP.Application.Abstractions.Repositories;
using ERP.Application.Common.Exceptions;
using ERP.Application.Features.Identity.Commands;
using ERP.Domain.Identity.Roles;

using MediatR;

public sealed class UpdateUserCommandHandler(
    IUserRepository userRepository,
    ICurrentUserService currentUserService)
    : IRequestHandler<UpdateUserCommand, bool>
{
    public async Task<bool> Handle(UpdateUserCommand request, CancellationToken cancellationToken)
    {
        if (!currentUserService.IsInRole(RoleConstants.Administrator))
        {
            var targetRoles = await userRepository.GetRoleNamesAsync(request.Id, cancellationToken);
            if (targetRoles.Any(r => r.Equals(RoleConstants.Administrator, StringComparison.OrdinalIgnoreCase)))
            {
                throw new ForbiddenException("Only an Administrator can modify an Administrator account.");
            }
        }

        return await userRepository.UpdateProfileAsync(
            request.Id,
            request.FirstName,
            request.LastName,
            request.Email,
            cancellationToken);
    }
}
