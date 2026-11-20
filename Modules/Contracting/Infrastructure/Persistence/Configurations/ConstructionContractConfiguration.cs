using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OfficeAutomation.Modules.Contracting.Domain.Entities;

namespace OfficeAutomation.Modules.Contracting.Infrastructure.Persistence.Configurations;

public sealed class ConstructionContractConfiguration : IEntityTypeConfiguration<ConstructionContract>
{
    public void Configure(EntityTypeBuilder<ConstructionContract> builder)
    {
        builder.ToTable("Cnt_ConstructionContracts");

        builder.HasKey(c => c.Id);

        builder.HasIndex(c => c.ContractNumber)
            .IsUnique()
            .HasDatabaseName("IX_Cnt_ConstructionContracts_ContractNumber");

        builder.HasIndex(c => c.WorkshopCode)
            .HasDatabaseName("IX_Cnt_ConstructionContracts_WorkshopCode");

        builder.HasIndex(c => c.ContractRowCode)
            .HasDatabaseName("IX_Cnt_ConstructionContracts_ContractRowCode");

        builder.HasIndex(c => c.RahkaranDetailCode)
            .HasDatabaseName("IX_Cnt_ConstructionContracts_RahkaranDetailCode");

        builder.HasIndex(c => c.Status)
            .HasDatabaseName("IX_Cnt_ConstructionContracts_Status");

        builder.Property(c => c.ContractNumber).HasMaxLength(100).IsRequired();
        builder.Property(c => c.Title).HasMaxLength(250).IsRequired();
        builder.Property(c => c.ProjectName).HasMaxLength(200).IsRequired();
        builder.Property(c => c.ProjectLocation).HasMaxLength(300);
        builder.Property(c => c.EmployerName).HasMaxLength(150).IsRequired();
        builder.Property(c => c.EmployerNationalId).HasMaxLength(50);
        builder.Property(c => c.WorkshopCode).HasMaxLength(20).IsRequired();
        builder.Property(c => c.ContractRowCode).HasMaxLength(10).IsRequired();
        builder.Property(c => c.RahkaranDetailCode).HasMaxLength(50);
        builder.Property(c => c.RahkaranContractCode).HasMaxLength(50);
        builder.Property(c => c.ClearanceNumber).HasMaxLength(100);
        builder.Property(c => c.Notes).HasMaxLength(2000);
        builder.Property(c => c.CreatedByUserId).HasMaxLength(450);

        // Monetary Precisions (decimal(18,2))
        builder.Property(c => c.InitialContractAmount).HasPrecision(18, 2);
        builder.Property(c => c.ApprovedAmendmentsDelta).HasPrecision(18, 2);
        builder.Property(c => c.EffectiveContractAmount).HasPrecision(18, 2);
        builder.Property(c => c.AdvancePaymentAmount).HasPrecision(18, 2);
        builder.Property(c => c.ContractorInsuranceAmount).HasPrecision(18, 2);
        builder.Property(c => c.EmployerInsuranceAmount).HasPrecision(18, 2);
        builder.Property(c => c.TotalInsuranceCeilingAmount).HasPrecision(18, 2);
        builder.Property(c => c.GoodPerformanceRetentionAmount).HasPrecision(18, 2);
        builder.Property(c => c.VatAmount).HasPrecision(18, 2);
        builder.Property(c => c.TotalAmountWithVat).HasPrecision(18, 2);

        // Rate Precisions (decimal(6,3))
        builder.Property(c => c.ContractorInsuranceRate).HasPrecision(6, 3);
        builder.Property(c => c.EmployerInsuranceRate).HasPrecision(6, 3);
        builder.Property(c => c.TotalInsuranceRate).HasPrecision(6, 3);
        builder.Property(c => c.GoodPerformanceRetentionRate).HasPrecision(6, 3);
        builder.Property(c => c.VatRate).HasPrecision(6, 3);
        builder.Property(c => c.AdvancePaymentRate).HasPrecision(6, 3);

        // Relationships
        builder.HasOne(c => c.Employer)
            .WithMany()
            .HasForeignKey(c => c.EmployerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(c => c.Clauses)
            .WithOne(cl => cl.ConstructionContract)
            .HasForeignKey(cl => cl.ConstructionContractId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(c => c.Amendments)
            .WithOne(a => a.ConstructionContract)
            .HasForeignKey(a => a.ConstructionContractId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(c => c.InsuranceEntries)
            .WithOne(i => i.ConstructionContract)
            .HasForeignKey(i => i.ConstructionContractId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(c => c.ProgressStatements)
            .WithOne(p => p.ConstructionContract)
            .HasForeignKey(p => p.ConstructionContractId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(c => c.GuaranteeItems)
            .WithOne(g => g.ConstructionContract)
            .HasForeignKey(g => g.ConstructionContractId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(c => c.AlertSubscriptions)
            .WithOne(s => s.ConstructionContract)
            .HasForeignKey(s => s.ConstructionContractId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(c => c.AlertLogs)
            .WithOne(l => l.ConstructionContract)
            .HasForeignKey(l => l.ConstructionContractId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
