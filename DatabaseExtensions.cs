using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OfficeAutomation.Services;

namespace OfficeAutomation;

public static class DatabaseExtensions
{
    public static void ApplyPendingMigrations(this IHost app)
    {
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DatabaseExtensions));
        DatabaseMigrationService.MigrateAllAsync(app.Services, logger).GetAwaiter().GetResult();
    }
}
