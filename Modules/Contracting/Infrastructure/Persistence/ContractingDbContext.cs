using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OfficeAutomation.Data;
using OfficeAutomation.Models;
using OfficeAutomation.Modules.Contracting.Domain.Entities;
using OfficeAutomation.Services.Tenancy;

namespace OfficeAutomation.Modules.Contracting.Infrastructure.Persistence;

/// <summary>
/// کانتکست ایزوله و اختصاصی ماژول پیمانکاری ساختمانی، بیمه ماده ۳۸، صورت‌وضعیت‌ها و تضامین
/// </summary>
public sealed class ContractingDbContext : ModularDbContext
{
    public ContractingDbContext(
        DbContextOptions<ContractingDbContext> options,
        ITenantIsolationService? tenantIsolationService = null)
        : base(options, tenantIsolationService)
    {
    }

    public DbSet<ConstructionContract> ConstructionContracts => Set<ConstructionContract>();
    public DbSet<ConstructionContractClause> ConstructionContractClauses => Set<ConstructionContractClause>();
    public DbSet<ConstructionContractAmendment> ConstructionContractAmendments => Set<ConstructionContractAmendment>();
    public DbSet<ContractInsuranceEntry> ContractInsuranceEntries => Set<ContractInsuranceEntry>();
    public DbSet<ContractProgressStatement> ContractProgressStatements => Set<ContractProgressStatement>();
    public DbSet<ContractGuaranteeItem> ContractGuaranteeItems => Set<ContractGuaranteeItem>();
    public DbSet<ContractAlertSubscription> ContractAlertSubscriptions => Set<ContractAlertSubscription>();
    public DbSet<ContractAlertLog> ContractAlertLogs => Set<ContractAlertLog>();

    // Referenced shared entities
    public DbSet<Employer> Employers => Set<Employer>();
    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ApplyTenantSchema(modelBuilder);

        // Ignore unused Identity artifacts in this DbContext scope
        modelBuilder.Ignore<IdentityUserRole<string>>();
        modelBuilder.Ignore<IdentityUserClaim<string>>();
        modelBuilder.Ignore<IdentityUserLogin<string>>();
        modelBuilder.Ignore<IdentityUserToken<string>>();
        modelBuilder.Ignore<IdentityRoleClaim<string>>();
        modelBuilder.Ignore<ApplicationRole>();
        modelBuilder.Ignore<Department>();

        // AspNetUsers lightweight mapping for alert recipient/creator relations
        modelBuilder.Entity<User>(builder =>
        {
            builder.ToTable("AspNetUsers", t => t.ExcludeFromMigrations());
            builder.Ignore(item => item.Department);
            builder.Ignore(item => item.Manager);
            builder.Ignore(item => item.ParentManagerUser);
            builder.Ignore(item => item.Employee);
        });

        // Shared Employers table mapping
        modelBuilder.Entity<Employer>(builder =>
        {
            builder.ToTable("Employers", t => t.ExcludeFromMigrations());
            builder.Ignore(item => item.Issuances);
            builder.Ignore(item => item.Invoices);
        });

        // AuditLogs table from ModularDbContext is already created globally
        modelBuilder.Entity<AuditLog>(builder =>
        {
            builder.ToTable("AuditLogs", t => t.ExcludeFromMigrations());
        });

        // Apply Contracting Entity Configurations
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(ContractingDbContext).Assembly,
            type => type.Namespace?.StartsWith("OfficeAutomation.Modules.Contracting.", StringComparison.Ordinal) == true);

        base.OnModelCreating(modelBuilder);
    }
}
