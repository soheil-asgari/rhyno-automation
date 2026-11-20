using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OfficeAutomation.Modules.Contracting.Domain.Entities;

namespace OfficeAutomation.Modules.Contracting.Infrastructure.Persistence.Configurations;

public sealed class ContractInsuranceEntryConfiguration : IEntityTypeConfiguration<ContractInsuranceEntry>
{
    public void Configure(EntityTypeBuilder<ContractInsuranceEntry> builder)
    {
        builder.ToTable("Cnt_ContractInsuranceEntries");

        builder.HasKey(e => e.Id);

        builder.HasIndex(e => new { e.ConstructionContractId, e.JalaliYear, e.JalaliMonth })
            .HasDatabaseName("IX_Cnt_ContractInsuranceEntries_Contract_Year_Month");

        builder.Property(e => e.PeriodLabel).HasMaxLength(20).IsRequired();
        builder.Property(e => e.ListReceiptNumber).HasMaxLength(50);
        builder.Property(e => e.TotalInsurableWages).HasPrecision(18, 2);
        builder.Property(e => e.DeclaredInsuranceAmount).HasPrecision(18, 2);
        builder.Property(e => e.OverrunAmountAtEntry).HasPrecision(18, 2);
        builder.Property(e => e.ReceiptFilePath).HasMaxLength(500);
        builder.Property(e => e.Notes).HasMaxLength(1000);
        builder.Property(e => e.CreatedByUserId).HasMaxLength(450);
    }
}
