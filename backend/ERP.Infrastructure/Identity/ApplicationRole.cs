namespace ERP.Infrastructure.Identity;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

using ERP.Domain.Shared.Abstractions;
using ERP.Domain.Shared.Exceptions;

using Microsoft.AspNetCore.Identity;

using DomainPermissions = ERP.Domain.Identity.Permissions.Permissions;

public class ApplicationRole : IdentityRole<int>, IAuditable, ISoftDeletable
{
    public string Permissions { get; set; } = "[]";

    public DateTimeOffset CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public DateTimeOffset? LastModifiedAt { get; set; }
    public string? LastModifiedBy { get; set; }

    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public string? DeletedBy { get; set; }

    public IReadOnlyList<string> GetPermissions()
    {
        if (string.IsNullOrWhiteSpace(Permissions))
            return [];

        try
        {
            return JsonSerializer.Deserialize<List<string>>(Permissions) ?? [];
        }
        catch
        {
            return [];
        }
    }

    public void SetPermissions(IEnumerable<string> permissions)
    {
        var knownPermissions = DomainPermissions.All;
        var list = (permissions ?? [])
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => p.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var perm in list)
        {
            if (!knownPermissions.Contains(perm, StringComparer.OrdinalIgnoreCase))
            {
                throw new BusinessRuleValidationException($"Unknown permission '{perm}'.");
            }
        }

        Permissions = JsonSerializer.Serialize(list);
    }

    public void UpdatePermissions(string? permissions)
    {
        var trimmedPermissions = permissions?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmedPermissions))
        {
            Permissions = "[]";
            return;
        }

        if (trimmedPermissions.StartsWith('['))
        {
            List<string>? parsed;
            try
            {
                parsed = JsonSerializer.Deserialize<List<string>>(trimmedPermissions);
            }
            catch (JsonException)
            {
                throw new BusinessRuleValidationException("Permissions must be a valid JSON string array.");
            }

            SetPermissions(parsed ?? []);
            return;
        }

        throw new BusinessRuleValidationException("Permissions must be a valid JSON string array.");
    }
}
