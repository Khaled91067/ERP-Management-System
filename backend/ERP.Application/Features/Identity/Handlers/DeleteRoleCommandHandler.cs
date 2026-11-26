namespace ERP.Application.Features.Identity.Handlers;

using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Repositories;
using ERP.Application.Features.Identity.Commands;

using MediatR;

public sealed class DeleteRoleCommandHandler(IRoleRepository roleRepository)
    : IRequestHandler<DeleteRoleCommand, bool>
{
    public Task<bool> Handle(DeleteRoleCommand request, CancellationToken cancellationToken)
    {
        return roleRepository.DeleteAsync(request.Id, cancellationToken);
    }
}
