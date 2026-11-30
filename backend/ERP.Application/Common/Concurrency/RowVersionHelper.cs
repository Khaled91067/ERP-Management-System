namespace ERP.Application.Common.Concurrency;

public static class RowVersionHelper
{
    public static string? Encode(byte[]? rowVersion)
        => rowVersion is { Length: > 0 } ? Convert.ToBase64String(rowVersion) : null;

    public static void ApplyIfPresent<T>(
        IGenericRepository<T> repository,
        T entity,
        string? rowVersion) where T : class
    {
        if (string.IsNullOrWhiteSpace(rowVersion))
        {
            return;
        }

        try
        {
            var bytes = Convert.FromBase64String(rowVersion.Trim());
            if (bytes.Length == 0)
            {
                throw new BusinessRuleValidationException("Invalid concurrency token.");
            }

            repository.SetOriginalRowVersion(entity, bytes);
        }
        catch (FormatException)
        {
            throw new BusinessRuleValidationException("Invalid concurrency token.");
        }
    }
}
