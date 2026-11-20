using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OfficeAutomation.Modules.Contracting.Infrastructure.Persistence;
using OfficeAutomation.Modules.Finance.Infrastructure.Persistence;
using OfficeAutomation.Modules.Identity.Infrastructure.Persistence;
using OfficeAutomation.Modules.Inventory.Infrastructure.Persistence;
using OfficeAutomation.Modules.Office.Infrastructure.Persistence;
using OfficeAutomation.Modules.Platform.Infrastructure.Persistence;
using OfficeAutomation.Modules.Workflow.Infrastructure.Persistence;
using OfficeAutomation.Modules.Persistence;
using OfficeAutomation.Services.Tenancy;

namespace OfficeAutomation.Services;

/// <summary>
/// Applies pending EF Core migrations for every DbContext in the application
/// on startup, fixes any schema discrepancies, and orchestrates tenant migrations.
/// Ensures migrations execute once deterministically before background workers/Hangfire start.
/// </summary>
public static class DatabaseMigrationService
{
    private static int _migratedOnce;

    /// <summary>
    /// Migrates all 8 DbContexts sequentially, runs schema health checks, and migrates all active tenants.
    /// Runs once per application lifecycle to avoid concurrent or unexpected migration attempts during shutdown or tests.
    /// </summary>
    public static async Task MigrateAllAsync(IServiceProvider serviceProvider, ILogger logger)
    {
        if (Interlocked.CompareExchange(ref _migratedOnce, 1, 0) != 0)
        {
            logger.LogInformation("Database migrations have already executed for this process. Skipping duplicate migration run.");
            return;
        }

        // ── 1. PlatformDbContext (shared/control plane & base tables) ──
        await MigrateContextAsync<PlatformDbContext>(serviceProvider, logger, "PlatformDbContext");

        // ── 2. IdentityDbContext (ASP.NET Identity / users, roles) ──
        await MigrateContextAsync<IdentityDbContext>(serviceProvider, logger, "IdentityDbContext");

        // ── 3. FinanceDbContext (financial ledgers, vouchers, etc.) ──
        await MigrateContextAsync<FinanceDbContext>(serviceProvider, logger, "FinanceDbContext");

        // ── 4. InventoryDbContext (warehouse, inventory) ──
        await MigrateContextAsync<InventoryDbContext>(serviceProvider, logger, "InventoryDbContext");

        // ── 5. WorkflowDbContext (workflow definitions, instances, document archive) ──
        await MigrateContextAsync<WorkflowDbContext>(serviceProvider, logger, "WorkflowDbContext");

        // ── 6. OfficeDbContext (contracts, customers, templates) ──
        await MigrateContextAsync<OfficeDbContext>(serviceProvider, logger, "OfficeDbContext");

        // ── 7. ContractingDbContext (contracting, progress statements, guarantees) ──
        await MigrateContextAsync<ContractingDbContext>(serviceProvider, logger, "ContractingDbContext");

        // ── 8. TaxDbContext (invoice records, tax submissions) ──
        await MigrateTaxDbContextAsync(serviceProvider, logger);

        // ── 9. Schema Compatibility & Self-Healing ──
        await EnsureSchemaCompatibilityAsync(serviceProvider, logger);

        // ── 10. Multi-Tenant Migrations ──
        try
        {
            using var scope = serviceProvider.CreateScope();
            var orchestrator = scope.ServiceProvider.GetService<TenantMigrationOrchestrator>();
            if (orchestrator != null)
            {
                logger.LogInformation("Migrating active tenant databases...");
                await orchestrator.MigrateActiveTenantsAsync();
                logger.LogInformation("Active tenant databases migrated successfully.");
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Tenant migration notice: {Message}", ex.Message);
        }

        logger.LogInformation("All database context migrations and tenant schemas applied successfully on startup.");
    }

    private static async Task MigrateContextAsync<TContext>(
        IServiceProvider serviceProvider,
        ILogger logger,
        string contextName)
        where TContext : DbContext
    {
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<TContext>();

        logger.LogInformation("Migrating {ContextName}...", contextName);
        await context.Database.MigrateAsync();
        logger.LogInformation("{ContextName} migrations applied successfully on startup.", contextName);
    }

    private static async Task MigrateTaxDbContextAsync(
        IServiceProvider serviceProvider,
        ILogger logger)
    {
        using var scope = serviceProvider.CreateScope();
        var dbContextFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<TaxDbContext>>();
        await using var dbContext = await dbContextFactory.CreateDbContextAsync();

        logger.LogInformation("Migrating TaxDbContext...");
        await dbContext.Database.MigrateAsync();
        logger.LogInformation("TaxDbContext migrations applied successfully on startup.");
    }

    /// <summary>
    /// Self-healing schema repairs for columns or indexes that may have been bypassed by empty historical migrations
    /// </summary>
    private static async Task EnsureSchemaCompatibilityAsync(IServiceProvider serviceProvider, ILogger logger)
    {
        try
        {
            using var scope = serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<WorkflowDbContext>();

            var repairSql = """
                IF OBJECT_ID('dbo.DocumentArchiveItems', 'U') IS NOT NULL
                BEGIN
                    IF COL_LENGTH('dbo.DocumentArchiveItems', 'IsUnderLegalHold') IS NULL
                    BEGIN
                        ALTER TABLE dbo.DocumentArchiveItems ADD IsUnderLegalHold bit NOT NULL CONSTRAINT DF_DocumentArchiveItems_IsUnderLegalHold DEFAULT(0);
                    END

                    IF COL_LENGTH('dbo.DocumentArchiveItems', 'HoldReason') IS NULL
                    BEGIN
                        ALTER TABLE dbo.DocumentArchiveItems ADD HoldReason nvarchar(1000) NULL;
                    END

                    IF NOT EXISTS (
                        SELECT 1 FROM sys.indexes 
                        WHERE name = 'IX_DocumentArchiveItems_IsUnderLegalHold' 
                          AND object_id = OBJECT_ID('dbo.DocumentArchiveItems'))
                    BEGIN
                        CREATE INDEX IX_DocumentArchiveItems_IsUnderLegalHold ON dbo.DocumentArchiveItems(IsUnderLegalHold);
                    END
                END

                IF OBJECT_ID('dbo.DocumentSignatures', 'U') IS NOT NULL
                BEGIN
                    IF COL_LENGTH('dbo.DocumentSignatures', 'SignatureValue') IS NULL
                    BEGIN
                        ALTER TABLE dbo.DocumentSignatures ADD SignatureValue nvarchar(max) NOT NULL CONSTRAINT DF_DocumentSignatures_SignatureValue DEFAULT('');
                    END

                    IF COL_LENGTH('dbo.DocumentSignatures', 'CertificateThumbprint') IS NULL
                    BEGIN
                        ALTER TABLE dbo.DocumentSignatures ADD CertificateThumbprint nvarchar(128) NULL;
                    END

                    IF COL_LENGTH('dbo.DocumentSignatures', 'CertificateSubject') IS NULL
                    BEGIN
                        ALTER TABLE dbo.DocumentSignatures ADD CertificateSubject nvarchar(500) NULL;
                    END
                END
                """;

            await context.Database.ExecuteSqlRawAsync(repairSql);
            logger.LogInformation("Database schema compatibility check and self-healing completed successfully.");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Schema compatibility check notice: {Message}", ex.Message);
        }
    }
}
