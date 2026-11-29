using Microsoft.EntityFrameworkCore;
using OfficeAutomation.Modules.Contracting.Application.DTOs;
using OfficeAutomation.Modules.Contracting.Domain.Entities;
using OfficeAutomation.Modules.Contracting.Domain.Enums;
using OfficeAutomation.Modules.Contracting.Infrastructure.Persistence;

namespace OfficeAutomation.Modules.Contracting.Application.Services;

/// <summary>
/// پیاده‌سازی سرویس محاسبات مالی و بازنگری تغییرات قراردادهای ساختمانی
/// </summary>
public class ContractingCalculationService : IContractingCalculationService
{
    private readonly ContractingDbContext _context;

    public ContractingCalculationService(ContractingDbContext context)
    {
        _context = context;
    }

    /// <inheritdoc />
    public ContractCalculationResultDto CalculateFinancials(
        decimal effectiveAmount,
        decimal contractorInsRate,
        decimal employerInsRate,
        decimal retentionRate,
        decimal vatRate)
    {
        var totalInsuranceRate = contractorInsRate + employerInsRate;

        var contractorInsuranceAmount = Math.Round(effectiveAmount * (contractorInsRate / 100m), 2, MidpointRounding.AwayFromZero);
        var employerInsuranceAmount = Math.Round(effectiveAmount * (employerInsRate / 100m), 2, MidpointRounding.AwayFromZero);
        var totalInsuranceCeilingAmount = Math.Round(effectiveAmount * (totalInsuranceRate / 100m), 2, MidpointRounding.AwayFromZero);
        var goodPerformanceRetentionAmount = Math.Round(effectiveAmount * (retentionRate / 100m), 2, MidpointRounding.AwayFromZero);
        var vatAmount = Math.Round(effectiveAmount * (vatRate / 100m), 2, MidpointRounding.AwayFromZero);
        var totalAmountWithVat = Math.Round(effectiveAmount + vatAmount, 2, MidpointRounding.AwayFromZero);

        // برآورد خالص دریافتی = مبلغ با ارزش افزوده منهای کسورات سپرده حسن انجام کار و سهم بیمه پیمانکار
        var estimatedNetReceivable = Math.Round(
            totalAmountWithVat - goodPerformanceRetentionAmount - contractorInsuranceAmount,
            2,
            MidpointRounding.AwayFromZero);

        return new ContractCalculationResultDto
        {
            EffectiveContractAmount = effectiveAmount,
            ContractorInsuranceRate = contractorInsRate,
            EmployerInsuranceRate = employerInsRate,
            TotalInsuranceRate = totalInsuranceRate,
            GoodPerformanceRetentionRate = retentionRate,
            VatRate = vatRate,
            ContractorInsuranceAmount = contractorInsuranceAmount,
            EmployerInsuranceAmount = employerInsuranceAmount,
            TotalInsuranceCeilingAmount = totalInsuranceCeilingAmount,
            GoodPerformanceRetentionAmount = goodPerformanceRetentionAmount,
            VatAmount = vatAmount,
            TotalAmountWithVat = totalAmountWithVat,
            EstimatedNetReceivable = estimatedNetReceivable
        };
    }

    /// <inheritdoc />
    public void ApplyFinancialsToContract(ConstructionContract contract)
    {
        // تنظیم نرخ‌های استاندارد در صورت عدم انتخاب حالت سفارشی
        if (contract.InsuranceType != ContractingInsuranceType.Custom)
        {
            switch (contract.InsuranceType)
            {
                case ContractingInsuranceType.CivilConstruction_6_6:
                    contract.ContractorInsuranceRate = 1.600m;
                    contract.EmployerInsuranceRate = 5.000m;
                    break;
                case ContractingInsuranceType.NonCivil_7_8:
                    contract.ContractorInsuranceRate = 7.800m;
                    contract.EmployerInsuranceRate = 0.000m;
                    break;
                case ContractingInsuranceType.NonCivil_16_67:
                    contract.ContractorInsuranceRate = 16.670m;
                    contract.EmployerInsuranceRate = 0.000m;
                    break;
            }
        }

        contract.TotalInsuranceRate = contract.ContractorInsuranceRate + contract.EmployerInsuranceRate;

        if (contract.GoodPerformanceRetentionRate <= 0m)
        {
            contract.GoodPerformanceRetentionRate = 10.000m;
        }

        if (contract.VatRate <= 0m)
        {
            contract.VatRate = 10.000m;
        }

        var calc = CalculateFinancials(
            contract.EffectiveContractAmount,
            contract.ContractorInsuranceRate,
            contract.EmployerInsuranceRate,
            contract.GoodPerformanceRetentionRate,
            contract.VatRate);

        contract.ContractorInsuranceAmount = calc.ContractorInsuranceAmount;
        contract.EmployerInsuranceAmount = calc.EmployerInsuranceAmount;
        contract.TotalInsuranceCeilingAmount = calc.TotalInsuranceCeilingAmount;
        contract.GoodPerformanceRetentionAmount = calc.GoodPerformanceRetentionAmount;
        contract.VatAmount = calc.VatAmount;
        contract.TotalAmountWithVat = calc.TotalAmountWithVat;
    }

    /// <inheritdoc />
    public async Task RecalculateContractFinancialsAsync(int contractId, CancellationToken cancellationToken = default)
    {
        var contract = await _context.ConstructionContracts
            .Include(c => c.Amendments)
            .FirstOrDefaultAsync(c => c.Id == contractId, cancellationToken);

        if (contract == null)
        {
            return;
        }

        // جمع الحاقیه‌های مصوب و تاییدشده
        var approvedAmendments = contract.Amendments.Where(a => a.IsApproved).ToList();
        var approvedAmountDelta = approvedAmendments.Sum(a => a.AmountDelta);
        var approvedDurationDays = approvedAmendments.Sum(a => a.DurationDeltaDays);

        contract.ApprovedAmendmentsDelta = approvedAmountDelta;
        contract.EffectiveContractAmount = contract.InitialContractAmount + approvedAmountDelta;

        // محاسبه تاریخ پایان موثر جدید
        if (contract.InitialEndDate.HasValue)
        {
            contract.EffectiveEndDate = contract.InitialEndDate.Value.AddDays(approvedDurationDays);
        }
        else if (contract.InitialDurationDays.HasValue && contract.InitialDurationDays.Value > 0)
        {
            // اگر تاریخ پایان اولیه ثبت نشده باشد، آن را از تاریخ شروع
            // (ابلاغ/امضا یا تحویل زمین) + مدت اولیه بازسازی می‌کنیم تا
            // «روزهای باقیمانده» در گرید صفر نشود.
            var startBase = contract.SignDate ?? contract.LandHandoverDate;
            if (startBase.HasValue)
            {
                var baseEnd = startBase.Value.AddDays(contract.InitialDurationDays.Value);
                contract.InitialEndDate = baseEnd;
                contract.EffectiveEndDate = baseEnd.AddDays(approvedDurationDays);
            }
        }
        else if (contract.LandHandoverDate.HasValue && contract.InitialDurationDays.HasValue)
        {
            var baseEnd = contract.LandHandoverDate.Value.AddDays(contract.InitialDurationDays.Value);
            contract.EffectiveEndDate = baseEnd.AddDays(approvedDurationDays);
        }

        ApplyFinancialsToContract(contract);
        contract.UpdatedAtUtc = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
    }
}
