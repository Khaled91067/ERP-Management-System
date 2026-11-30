namespace ERP.Infrastructure.Services;

using ERP.Application.Abstractions.Communications;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

public sealed class LoggingEmailSender(
    ILogger<LoggingEmailSender> logger,
    IHostEnvironment environment) : IEmailSender
{
    public Task SendAsync(string toEmail, string subject, string body, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Dispatching email to {ToEmail} with subject '{Subject}'.", toEmail, subject);
        if (environment.IsDevelopment())
        {
            logger.LogDebug("Email body for {ToEmail}: {Body}", toEmail, body);
        }
        else
        {
            logger.LogDebug("Email body for {ToEmail} redacted in non-development environment.", toEmail);
        }

        return Task.CompletedTask;
    }
}
