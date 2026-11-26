namespace ERP.Infrastructure.Persistence.Seeding;

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

public class DbInitializer
{
    private static readonly SemaphoreSlim _initLock = new(1, 1);

    private readonly AppDbContext _context;
    private readonly IEnumerable<ISeeder> _seeders;
    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<DbInitializer> _logger;

    public DbInitializer(
        AppDbContext context,
        IEnumerable<ISeeder> seeders,
        IConfiguration configuration,
        IHostEnvironment environment,
        ILogger<DbInitializer> logger)
    {
        _context = context;
        _seeders = seeders;
        _configuration = configuration;
        _environment = environment;
        _logger = logger;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        var isDevelopment = _environment.IsDevelopment();
        var autoMigrate = _configuration.GetValue<bool>("Database:AutoMigrate");

        if (!isDevelopment && !autoMigrate)
        {
            _logger.LogInformation(
                "Skipping automatic database migration and seeding in '{Environment}' environment (Database:AutoMigrate is not enabled).",
                _environment.EnvironmentName);
            return;
        }

        await _initLock.WaitAsync(cancellationToken);
        try
        {
            _logger.LogInformation("Migrating database...");
            await _context.Database.MigrateAsync(cancellationToken);

            _logger.LogInformation("Executing seeders...");
            foreach (var seeder in _seeders)
            {
                await seeder.SeedAsync(cancellationToken);
            }

            _logger.LogInformation("Database initialization completed successfully.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "An error occurred while initializing the database.");
            throw;
        }
        finally
        {
            _initLock.Release();
        }
    }
}
