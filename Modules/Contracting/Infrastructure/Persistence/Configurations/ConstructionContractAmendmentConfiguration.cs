using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OfficeAutomation.Modules.Contracting.Domain.Entities;

namespace OfficeAutomation.Modules.Contracting.Infrastructure.Persistence.Configurations;

public sealed class ConstructionContractAmendmentConfiguration : IEntityTypeConfiguration<ConstructionContractAmendment>
{
    public void Configure(EntityTypeBuilder<ConstructionContractAmendment> builder)
    {
        builder.ToTable("Cnt_ConstructionContractAmendments");

        builder.HasKey(a => a.Id);

        builder.HasIndex(a => a.ConstructionContractId)
            .HasDatabaseName("IX_Cnt_ConstructionContractAmendments_ContractId");

        builder.Property(a => a.AmendmentNumber).HasMaxLength(50).IsRequired();
        builder.Property(a => a.Title).HasMaxLength(200).IsRequired();
        builder.Property(a => a.AmountDelta).HasPrecision(18, 2);
        builder.Property(a => a.AttachmentPath).HasMaxLength(500);
        builder.Property(a => a.Description).HasMaxLength(1000);
    }
}
