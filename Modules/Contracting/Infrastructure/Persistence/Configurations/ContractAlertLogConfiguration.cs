using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OfficeAutomation.Modules.Contracting.Domain.Entities;

namespace OfficeAutomation.Modules.Contracting.Infrastructure.Persistence.Configurations;

public sealed class ContractAlertLogConfiguration : IEntityTypeConfiguration<ContractAlertLog>
{
    public void Configure(EntityTypeBuilder<ContractAlertLog> builder)
    {
        builder.ToTable("Cnt_ContractAlertLogs");

        builder.HasKey(l => l.Id);

        builder.HasIndex(l => new { l.ConstructionContractId, l.ThresholdKey })
            .HasDatabaseName("IX_Cnt_ContractAlertLogs_Contract_ThresholdKey");

        builder.Property(l => l.UserId).HasMaxLength(450);
        builder.Property(l => l.MobileNumber).HasMaxLength(30);
        builder.Property(l => l.ThresholdKey).HasMaxLength(100).IsRequired();
        builder.Property(l => l.MessageBody).HasMaxLength(1000).IsRequired();
        builder.Property(l => l.ProviderResponse).HasMaxLength(1000);
    }
}
