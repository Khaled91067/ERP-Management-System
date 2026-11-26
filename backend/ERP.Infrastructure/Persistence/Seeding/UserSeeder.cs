namespace ERP.Infrastructure.Persistence.Seeding;

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using ERP.Domain.Shared.ValueObjects;
using ERP.Infrastructure.Identity;

using Microsoft.AspNetCore.Identity;

public class UserSeeder : ISeeder
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<ApplicationRole> _roleManager;

    public UserSeeder(
        UserManager<ApplicationUser> userManager,
        RoleManager<ApplicationRole> roleManager)
    {
        _userManager = userManager;
        _roleManager = roleManager;
    }

    private sealed class UserSeedDto
    {
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string RoleName { get; set; } = string.Empty;
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var dtos = await SeedHelper.ReadSeedDataAsync<UserSeedDto>("users.json");
        if (dtos.Count == 0)
            return;

        foreach (var dto in dtos)
        {
            var emailVo = new Email(dto.Email);
            var role = await _roleManager.FindByNameAsync(dto.RoleName);
            if (role is null)
                continue;

            var existing = await _userManager.FindByEmailAsync(emailVo.Value);
            if (existing is null)
            {
                var user = new ApplicationUser
                {
                    UserName = emailVo.Value,
                    Email = emailVo.Value,
                    FirstName = dto.FirstName.Trim(),
                    LastName = dto.LastName.Trim(),
                    EmailConfirmed = true,
                    IsActive = true
                };

                var createResult = await _userManager.CreateAsync(user, dto.Password);
                if (!createResult.Succeeded)
                {
                    throw new InvalidOperationException(
                        $"Failed to seed user '{dto.Email}': {string.Join("; ", createResult.Errors.Select(e => e.Description))}");
                }

                var addRoleResult = await _userManager.AddToRoleAsync(user, role.Name!);
                if (!addRoleResult.Succeeded)
                {
                    throw new InvalidOperationException(
                        $"Failed to assign role '{dto.RoleName}' to seeded user '{dto.Email}': {string.Join("; ", addRoleResult.Errors.Select(e => e.Description))}");
                }

                continue;
            }

            if (!await _userManager.IsInRoleAsync(existing, role.Name!))
            {
                var addRoleResult = await _userManager.AddToRoleAsync(existing, role.Name!);
                if (!addRoleResult.Succeeded)
                {
                    throw new InvalidOperationException(
                        $"Failed to assign role '{dto.RoleName}' to existing seeded user '{dto.Email}': {string.Join("; ", addRoleResult.Errors.Select(e => e.Description))}");
                }
            }
        }
    }
}
