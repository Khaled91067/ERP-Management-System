namespace ERP.Infrastructure.Services;

using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Communications;

using Microsoft.Extensions.Logging;

public sealed class LoggingEmailSender(ILogger<LoggingEmailSender> logger) : IEmailSender
{
    public Task SendAsync(string toEmail, string subject, string body, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Dispatching email to {ToEmail} with subject '{Subject}'.", toEmail, subject);
        logger.LogDebug("Email body for {ToEmail}: {Body}", toEmail, body);
        return Task.CompletedTask;
    }
}
