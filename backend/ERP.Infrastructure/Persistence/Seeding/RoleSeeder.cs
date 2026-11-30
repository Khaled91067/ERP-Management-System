namespace ERP.Infrastructure.Persistence.Seeding;

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using ERP.Domain.Identity.Permissions;
using ERP.Infrastructure.Identity;

using Microsoft.AspNetCore.Identity;

public class RoleSeeder : ISeeder
{
    private readonly RoleManager<ApplicationRole> _roleManager;

    public RoleSeeder(RoleManager<ApplicationRole> roleManager)
    {
        _roleManager = roleManager;
    }

    private sealed class RoleSeedDto
    {
        public string Name { get; set; } = string.Empty;
        public string Permissions { get; set; } = string.Empty;
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var dtos = await SeedHelper.ReadSeedDataAsync<RoleSeedDto>("roles.json");
        if (dtos.Count == 0)
            return;

        foreach (var dto in dtos)
        {
            var existing = await _roleManager.FindByNameAsync(dto.Name);
            if (existing is null)
            {
                var role = new ApplicationRole { Name = dto.Name.Trim() };
                role.UpdatePermissions(dto.Permissions);

                var createResult = await _roleManager.CreateAsync(role);
                if (!createResult.Succeeded)
                {
                    throw new InvalidOperationException(
                        $"Failed to seed role '{dto.Name}': {string.Join("; ", createResult.Errors.Select(e => e.Description))}");
                }

                continue;
            }

            var isAdministrator = string.Equals(
                existing.Name ?? dto.Name,
                ERP.Domain.Identity.Roles.RoleConstants.Administrator,
                StringComparison.OrdinalIgnoreCase);

            if (isAdministrator)
            {
                var current = existing.GetPermissions();
                var missing = Permissions.All.Except(current, StringComparer.OrdinalIgnoreCase).ToList();
                if (missing.Count > 0)
                {
                    existing.SetPermissions(Permissions.All);
                    var updateResult = await _roleManager.UpdateAsync(existing);
                    if (!updateResult.Succeeded)
                    {
                        throw new InvalidOperationException(
                            $"Failed to sync permissions for seeded role '{dto.Name}': "
                            + string.Join("; ", updateResult.Errors.Select(e => e.Description)));
                    }
                }

                continue;
            }

            if (string.IsNullOrWhiteSpace(existing.Permissions) || existing.Permissions == "[]")
            {
                var defaultPerms = Permissions.GetDefaultPermissions(existing.Name ?? dto.Name);
                if (defaultPerms.Count > 0)
                {
                    existing.SetPermissions(defaultPerms);
                    var updateResult = await _roleManager.UpdateAsync(existing);
                    if (!updateResult.Succeeded)
                    {
                        throw new InvalidOperationException(
                            $"Failed to update permissions for seeded role '{dto.Name}': "
                            + string.Join("; ", updateResult.Errors.Select(e => e.Description)));
                    }
                }
            }
        }
    }
}
