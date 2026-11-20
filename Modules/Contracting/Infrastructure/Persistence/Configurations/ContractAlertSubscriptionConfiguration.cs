using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OfficeAutomation.Modules.Contracting.Domain.Entities;

namespace OfficeAutomation.Modules.Contracting.Infrastructure.Persistence.Configurations;

public sealed class ContractAlertSubscriptionConfiguration : IEntityTypeConfiguration<ContractAlertSubscription>
{
    public void Configure(EntityTypeBuilder<ContractAlertSubscription> builder)
    {
        builder.ToTable("Cnt_ContractAlertSubscriptions");

        builder.HasKey(s => s.Id);

        builder.HasIndex(s => s.ConstructionContractId)
            .HasDatabaseName("IX_Cnt_ContractAlertSubscriptions_ContractId");

        builder.Property(s => s.UserId).HasMaxLength(450);
        builder.Property(s => s.RecipientFullName).HasMaxLength(150).IsRequired();
        builder.Property(s => s.MobileNumber).HasMaxLength(30).IsRequired();
        builder.Property(s => s.RialWarningThresholdsCsv).HasMaxLength(100).IsRequired();
        builder.Property(s => s.DaysWarningThresholdsCsv).HasMaxLength(100).IsRequired();

        builder.HasOne(s => s.User)
            .WithMany()
            .HasForeignKey(s => s.UserId)
            .OnDelete(DeleteBehavior.SetNull);

        // NOTE: NoAction (not SetNull) is required here. Cnt_ContractAlertLogs already has a
        // cascading FK to Cnt_ConstructionContracts, and Cnt_ContractAlertSubscriptions also
        // cascades from Cnt_ConstructionContracts. A SetNull/Cascade on this second path would
        // create multiple cascade paths, which SQL Server rejects with error 1785.
        builder.HasMany(s => s.AlertLogs)
            .WithOne(l => l.Subscription)
            .HasForeignKey(l => l.SubscriptionId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
