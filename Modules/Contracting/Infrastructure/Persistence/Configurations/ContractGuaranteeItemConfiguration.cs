using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OfficeAutomation.Modules.Contracting.Domain.Entities;

namespace OfficeAutomation.Modules.Contracting.Infrastructure.Persistence.Configurations;

public sealed class ContractGuaranteeItemConfiguration : IEntityTypeConfiguration<ContractGuaranteeItem>
{
    public void Configure(EntityTypeBuilder<ContractGuaranteeItem> builder)
    {
        builder.ToTable("Cnt_ContractGuaranteeItems");

        builder.HasKey(g => g.Id);

        builder.HasIndex(g => g.ConstructionContractId)
            .HasDatabaseName("IX_Cnt_ContractGuaranteeItems_ContractId");

        builder.HasIndex(g => g.GuaranteeNumber)
            .HasDatabaseName("IX_Cnt_ContractGuaranteeItems_GuaranteeNumber");

        builder.Property(g => g.GuaranteeType).HasMaxLength(100).IsRequired();
        builder.Property(g => g.BankName).HasMaxLength(150).IsRequired();
        builder.Property(g => g.GuaranteeNumber).HasMaxLength(100).IsRequired();
        builder.Property(g => g.Amount).HasPrecision(18, 2);
        builder.Property(g => g.Status).HasMaxLength(50).IsRequired();
        builder.Property(g => g.AttachmentPath).HasMaxLength(500);
        builder.Property(g => g.Notes).HasMaxLength(1000);
    }
}
