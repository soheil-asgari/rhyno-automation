using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OfficeAutomation.Modules.Contracting.Domain.Entities;

namespace OfficeAutomation.Modules.Contracting.Infrastructure.Persistence.Configurations;

public sealed class ConstructionContractClauseConfiguration : IEntityTypeConfiguration<ConstructionContractClause>
{
    public void Configure(EntityTypeBuilder<ConstructionContractClause> builder)
    {
        builder.ToTable("Cnt_ConstructionContractClauses");

        builder.HasKey(c => c.Id);

        builder.HasIndex(c => c.ConstructionContractId)
            .HasDatabaseName("IX_Cnt_ConstructionContractClauses_ContractId");

        builder.Property(c => c.ClauseNumber).HasMaxLength(50).IsRequired();
        builder.Property(c => c.Title).HasMaxLength(200).IsRequired();
        builder.Property(c => c.FullText).HasMaxLength(4000).IsRequired();
        builder.Property(c => c.ObligationOwner).HasMaxLength(50).IsRequired();
        builder.Property(c => c.ComplianceNotes).HasMaxLength(1000);
    }
}
