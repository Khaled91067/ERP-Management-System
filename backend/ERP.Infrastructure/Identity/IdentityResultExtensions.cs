namespace ERP.Infrastructure.Identity;

using System;
using System.Collections.Generic;
using System.Linq;

using ERP.Domain.Shared.Exceptions;

using FluentValidation;
using FluentValidation.Results;

using Microsoft.AspNetCore.Identity;

internal static class IdentityResultExtensions
{
    private static readonly string[] ConflictCodes =
    [
        "DuplicateEmail",
        "DuplicateUserName",
        "DuplicateRoleName",
        "ConcurrencyFailure"
    ];

    public static void EnsureSucceeded(this IdentityResult result, string passwordFieldName = "Password")
    {
        if (result.Succeeded)
            return;

        if (result.Errors.Any(e => ConflictCodes.Contains(e.Code, StringComparer.Ordinal)))
        {
            throw new ConflictException(string.Join("; ", result.Errors.Select(e => e.Description)));
        }

        var failures = new List<ValidationFailure>();
        foreach (var error in result.Errors)
        {
            if (string.Equals(error.Code, "PasswordMismatch", StringComparison.Ordinal))
            {
                failures.Add(new ValidationFailure("CurrentPassword", error.Description));
            }
            else if (error.Code.StartsWith("Password", StringComparison.Ordinal))
            {
                failures.Add(new ValidationFailure(passwordFieldName, error.Description));
            }
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        throw new BusinessRuleValidationException(string.Join("; ", result.Errors.Select(e => e.Description)));
    }
}
