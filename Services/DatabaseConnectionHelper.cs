using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace OfficeAutomation.Services;

/// <summary>
/// Helper for auto-detecting, starting, or finding active SQL Server instances across different machines.
/// Ensures the application can run cleanly on developer workstations without silently hijacking explicit/production connection strings.
/// </summary>
public static class DatabaseConnectionHelper
{
    public static string EnsureSqlServerConnection(
        IConfiguration configuration,
        IHostEnvironment? environment = null,
        ILogger? logger = null)
    {
        var configured = configuration.GetConnectionString("PlatformConnection")
            ?? configuration.GetConnectionString("DefaultConnection");

        var isDev = environment?.IsDevelopment() ?? true;

        // If an explicit connection string is already configured:
        if (!string.IsNullOrWhiteSpace(configured))
        {
            // 1. If it connects, use it directly without changes.
            if (CanConnect(configured, logger))
            {
                logger?.LogInformation("Connected successfully to configured SQL Server database instance.");
                return configured;
            }

            // 2. Identify whether the configured target is a local dev instance
            var isLocalTarget = configured.Contains("localdb", StringComparison.OrdinalIgnoreCase)
                             || configured.Contains("localhost", StringComparison.OrdinalIgnoreCase)
                             || configured.Contains("127.0.0.1", StringComparison.OrdinalIgnoreCase)
                             || configured.Contains("Server=.", StringComparison.OrdinalIgnoreCase);

            // If it's a production or explicit remote connection string (not a local dev instance):
            // DO NOT hijack it or switch servers! Log the error clearly and retain the configured string.
            if (!isDev || !isLocalTarget)
            {
                logger?.LogWarning("Configured SQL Server connection ({ConnStr}) could not be reached. Retaining configured connection string without redirecting.", MaskPassword(configured));
                return configured;
            }

            // 3. For local development on Windows: if LocalDB was requested, attempt to start it
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows) &&
                configured.Contains("localdb", StringComparison.OrdinalIgnoreCase))
            {
                TryStartLocalDb(logger);
                if (CanConnect(configured, logger))
                {
                    logger?.LogInformation("Successfully started and connected to LocalDB instance.");
                    return configured;
                }
            }
        }

        // 4. In development, if no connection string was configured or local dev instance was unreachable:
        // Probe common local development instances with clean logging
        string targetDb = "OfficeAutoDb";
        if (!string.IsNullOrWhiteSpace(configured))
        {
            try
            {
                var parsed = new SqlConnectionStringBuilder(configured);
                if (!string.IsNullOrWhiteSpace(parsed.InitialCatalog))
                {
                    targetDb = parsed.InitialCatalog;
                }
            }
            catch { }
        }

        var localCandidates = new[]
        {
            $"Server=(localdb)\\mssqllocaldb;Database={targetDb};Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True",
            $"Server=.;Database={targetDb};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true",
            $"Server=localhost;Database={targetDb};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true",
            $"Server=localhost\\SQLEXPRESS;Database={targetDb};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true",
            $"Server=127.0.0.1,1433;Database={targetDb};User Id=sa;Password=Rhyno@2024Secure!;TrustServerCertificate=True;MultipleActiveResultSets=true"
        };

        foreach (var candidate in localCandidates)
        {
            if (CanConnect(candidate, logger))
            {
                var candidateSource = new SqlConnectionStringBuilder(candidate).DataSource;
                logger?.LogInformation("Auto-detected local development SQL Server at: {DataSource}", candidateSource);
                return candidate;
            }
        }

        var fallback = configured ?? $"Server=(localdb)\\mssqllocaldb;Database={targetDb};Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True";
        logger?.LogWarning("No responding local SQL Server found. Retaining connection string: {ConnStr}", MaskPassword(fallback));
        return fallback;
    }

    private static bool CanConnect(string connectionString, ILogger? logger)
    {
        try
        {
            var testBuilder = new SqlConnectionStringBuilder(connectionString)
            {
                InitialCatalog = "master",
                ConnectTimeout = 3
            };

            using var conn = new SqlConnection(testBuilder.ConnectionString);
            conn.Open();
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void TryStartLocalDb(ILogger? logger)
    {
        try
        {
            logger?.LogInformation("Starting MSSQLLocalDB service via sqllocaldb CLI...");
            var psi = new ProcessStartInfo
            {
                FileName = "sqllocaldb",
                Arguments = "start mssqllocaldb",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            using var proc = Process.Start(psi);
            proc?.WaitForExit(4000);
        }
        catch
        {
            // Ignored if sqllocaldb CLI is not installed
        }
    }

    private static string MaskPassword(string connectionString)
    {
        try
        {
            var b = new SqlConnectionStringBuilder(connectionString);
            if (!string.IsNullOrEmpty(b.Password))
            {
                b.Password = "******";
            }
            return b.ConnectionString;
        }
        catch
        {
            return connectionString;
        }
    }
}
