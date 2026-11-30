namespace ERP.Application.Abstractions.Authentication;

public interface IUserSecurityStampCache
{
    Task<bool> IsValidAsync(int userId, string securityStamp, CancellationToken cancellationToken = default);
    void InvalidateUser(int userId);
    void InvalidateUsers(IEnumerable<int> userIds);
}
