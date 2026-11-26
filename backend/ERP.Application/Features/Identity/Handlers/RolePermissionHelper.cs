namespace ERP.Application.Features.Identity.Handlers;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

internal static class RolePermissionHelper
{
    public static HashSet<string> ParsePermissions(string? permissionsJson)
    {
        if (string.IsNullOrWhiteSpace(permissionsJson))
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<List<string>>(permissionsJson);
            if (parsed is null)
            {
                return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            }

            return parsed
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Select(p => p.Trim())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
        }
        catch (JsonException)
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    public static bool AreEquivalent(string? permissionsJsonA, string? permissionsJsonB)
    {
        var setA = ParsePermissions(permissionsJsonA);
        var setB = ParsePermissions(permissionsJsonB);
        return setA.SetEquals(setB);
    }
}
