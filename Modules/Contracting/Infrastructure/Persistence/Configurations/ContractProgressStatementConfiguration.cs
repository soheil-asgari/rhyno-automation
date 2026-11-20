using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OfficeAutomation.Modules.Contracting.Domain.Entities;

namespace OfficeAutomation.Modules.Contracting.Infrastructure.Persistence.Configurations;

public sealed class ContractProgressStatementConfiguration : IEntityTypeConfiguration<ContractProgressStatement>
{
    public void Configure(EntityTypeBuilder<ContractProgressStatement> builder)
    {
        builder.ToTable("Cnt_ContractProgressStatements");

        builder.HasKey(p => p.Id);

        builder.HasIndex(p => p.ConstructionContractId)
            .HasDatabaseName("IX_Cnt_ContractProgressStatements_ContractId");

        builder.HasIndex(p => p.ExternalStatementId)
            .HasDatabaseName("IX_Cnt_ContractProgressStatements_ExternalStatementId");

        builder.Property(p => p.SourceSystem).HasMaxLength(50).IsRequired();
        builder.Property(p => p.ExternalStatementId).HasMaxLength(100);
        builder.Property(p => p.StatementNumber).HasMaxLength(50).IsRequired();
        builder.Property(p => p.StatementType).HasMaxLength(50).IsRequired();
        builder.Property(p => p.RahkaranVoucherNumber).HasMaxLength(50);
        builder.Property(p => p.DiscrepancyNotes).HasMaxLength(1000);

        builder.Property(p => p.GrossCumulativeAmount).HasPrecision(18, 2);
        builder.Property(p => p.CurrentPeriodGrossAmount).HasPrecision(18, 2);
        builder.Property(p => p.ApprovedAmount).HasPrecision(18, 2);
        builder.Property(p => p.RetentionDeductionAmount).HasPrecision(18, 2);
        builder.Property(p => p.EmployerInsuranceWithheldAmount).HasPrecision(18, 2);
        builder.Property(p => p.AdvanceAmortizationAmount).HasPrecision(18, 2);
        builder.Property(p => p.TaxOrOtherDeductions).HasPrecision(18, 2);
        builder.Property(p => p.VatAmount).HasPrecision(18, 2);
        builder.Property(p => p.NetPayableAmount).HasPrecision(18, 2);
    }
}
