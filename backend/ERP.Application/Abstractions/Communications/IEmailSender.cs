namespace ERP.Application.Abstractions.Communications;

using System.Threading;
using System.Threading.Tasks;

public interface IEmailSender
{
    Task SendAsync(string toEmail, string subject, string body, CancellationToken cancellationToken = default);
}
