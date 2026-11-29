using Microsoft.EntityFrameworkCore;
using OfficeAutomation.Modules.Contracting.Application.DTOs;
using OfficeAutomation.Modules.Contracting.Domain.Entities;
using OfficeAutomation.Modules.Contracting.Domain.Enums;
using OfficeAutomation.Modules.Contracting.Infrastructure.Persistence;

namespace OfficeAutomation.Modules.Contracting.Application.Services;

/// <summary>
/// پیاده‌سازی سرویس کوئری اعتبارات بیمه، پیش‌نمایش محاسبات و تجمیع داده‌های قرارداد
/// این سرویس کاملاً Read-Only بوده و به هیچ ارزیاب یا موتور هشداری وابستگی ندارد.
/// </summary>
public class ContractInsuranceCreditQueryService : IContractInsuranceCreditQueryService
{
    private readonly ContractingDbContext _context;

    public ContractInsuranceCreditQueryService(ContractingDbContext context)
    {
        _context = context;
    }

    /// <inheritdoc />
    public async Task<ContractInsuranceCreditSummaryDto> GetCreditSummaryAsync(
        int contractId,
        CancellationToken cancellationToken = default)
    {
        var contract = await _context.ConstructionContracts
            .Include(c => c.InsuranceEntries)
            .Include(c => c.ProgressStatements)
            .FirstOrDefaultAsync(c => c.Id == contractId, cancellationToken);

        if (contract == null)
        {
            throw new InvalidOperationException($"قرارداد پیمانکاری با شناسه {contractId} یافت نشد.");
        }

        // ── ۱. محاسبات اعتبار ریالی بیمه ─────────────────────────────────
        // سقف اعتبار ریالی بیمه همیشه از مبلغ موثر جاری و نرخ کل بیمه محاسبه می‌شود
        // تا با تغییر الحاقیه‌ها و مبلغ موثر پیمان کاملاً همگام بماند.
        var ceilingRate = contract.TotalInsuranceRate > 0m
            ? contract.TotalInsuranceRate
            : (contract.ContractorInsuranceRate + contract.EmployerInsuranceRate);
        var computedCeiling = (ceilingRate > 0m && contract.EffectiveContractAmount > 0m)
            ? Math.Round(contract.EffectiveContractAmount * (ceilingRate / 100m), 2, MidpointRounding.AwayFromZero)
            : 0m;
        var totalInsuranceCeiling = computedCeiling > 0m
            ? computedCeiling
            : contract.TotalInsuranceCeilingAmount;
        var totalUsedInsurance = contract.InsuranceEntries.Sum(e => e.DeclaredInsuranceAmount);
        var remainingRialCredit = totalInsuranceCeiling - totalUsedInsurance;
        var rialUsagePercent = totalInsuranceCeiling > 0
            ? Math.Round((totalUsedInsurance / totalInsuranceCeiling) * 100m, 2, MidpointRounding.AwayFromZero)
            : 0m;
        var isOverrun = totalInsuranceCeiling > 0 && totalUsedInsurance > totalInsuranceCeiling;
        var overrunAmount = isOverrun ? (totalUsedInsurance - totalInsuranceCeiling) : 0m;

        ContractCreditHealthStatus healthStatus;
        string healthStatusTitle;
        if (isOverrun)
        {
            healthStatus = ContractCreditHealthStatus.Overrun;
            healthStatusTitle = "اضافه مصرف مازاد بر سقف";
        }
        else if (rialUsagePercent >= 90.0m)
        {
            healthStatus = ContractCreditHealthStatus.Critical;
            healthStatusTitle = "وضعیت بحرانی (بیش از ۹۰٪)";
        }
        else if (rialUsagePercent >= 75.0m)
        {
            healthStatus = ContractCreditHealthStatus.Warning;
            healthStatusTitle = "آستانه هشدار (۷۵ الی ۸۹.۹٪)";
        }
        else
        {
            healthStatus = ContractCreditHealthStatus.Healthy;
            healthStatusTitle = "عادی و مطلوب";
        }

        // ── ۲. محاسبات اعتبار زمانی پیمان ─────────────────────────────────
        var startDate = contract.LandHandoverDate ?? contract.SignDate ?? contract.CreatedAtUtc;
        var effectiveEndDate = contract.EffectiveEndDate ?? contract.InitialEndDate
            ?? startDate.AddDays(contract.InitialDurationDays ?? 0);

        var totalDurationDays = Math.Max(1, (int)(effectiveEndDate.Date - startDate.Date).TotalDays);
        var elapsedDays = Math.Max(0, (int)(DateTime.UtcNow.Date - startDate.Date).TotalDays);
        var remainingDays = (int)(effectiveEndDate.Date - DateTime.UtcNow.Date).TotalDays;
        var isTimeExpired = remainingDays <= 0;
        var timeUsagePercent = totalDurationDays > 0
            ? Math.Round(((decimal)elapsedDays / totalDurationDays) * 100m, 2, MidpointRounding.AwayFromZero)
            : 0m;

        ContractTimeHealthStatus timeHealthStatus;
        string timeHealthStatusTitle;
        if (isTimeExpired)
        {
            timeHealthStatus = ContractTimeHealthStatus.Expired;
            timeHealthStatusTitle = "منقضی‌شده";
        }
        else if (remainingDays <= 10)
        {
            timeHealthStatus = ContractTimeHealthStatus.Critical;
            timeHealthStatusTitle = "بحرانی (۱ الی ۱۰ روز)";
        }
        else if (remainingDays <= 30)
        {
            timeHealthStatus = ContractTimeHealthStatus.Warning;
            timeHealthStatusTitle = "هشدار (۱۱ الی ۳۰ روز)";
        }
        else
        {
            timeHealthStatus = ContractTimeHealthStatus.Healthy;
            timeHealthStatusTitle = "مطلوب (بیش از ۳۰ روز)";
        }

        // ── ۳. تحلیل نرخ سوخت (Burn-Rate Insight) ─────────────────────────
        var approvedProgressAmount = contract.ProgressStatements.Any()
            ? Math.Max(contract.ProgressStatements.Sum(s => s.ApprovedAmount), contract.ProgressStatements.Max(s => s.GrossCumulativeAmount))
            : 0m;

        var financialProgressPercent = contract.EffectiveContractAmount > 0
            ? Math.Round((approvedProgressAmount / contract.EffectiveContractAmount) * 100m, 2, MidpointRounding.AwayFromZero)
            : 0m;

        var outpacingDeltaPercent = rialUsagePercent - financialProgressPercent;
        var isOutpacing = outpacingDeltaPercent > 15.0m;

        string burnRateMessage;
        if (isOutpacing)
        {
            burnRateMessage = $"هشدار نرخ سوخت بیمه: روند مصرف بیمه ({rialUsagePercent:N1}٪) از پیشرفت ریالی و صورت‌وضعیت‌های کارکرد ({financialProgressPercent:N1}٪) به میزان {outpacingDeltaPercent:N1}٪ جلوتر است که حاکی از خطر جدی اضافه مصرف در ماه‌های آتی است.";
        }
        else
        {
            burnRateMessage = $"نرخ مصرف بیمه ({rialUsagePercent:N1}٪) متناسب با پیشرفت مالی و کارکرد تأییدشده پروژه ({financialProgressPercent:N1}٪) می‌باشد.";
        }

        return new ContractInsuranceCreditSummaryDto
        {
            ContractId = contract.Id,
            ContractNumber = contract.ContractNumber,
            ContractTitle = contract.Title,
            TotalInsuranceCeiling = totalInsuranceCeiling,
            TotalUsedInsurance = totalUsedInsurance,
            RemainingRialCredit = remainingRialCredit,
            RialUsagePercent = rialUsagePercent,
            IsOverrun = isOverrun,
            OverrunAmount = overrunAmount,
            HealthStatus = healthStatus,
            HealthStatusTitle = healthStatusTitle,
            StartDate = startDate,
            EffectiveEndDate = effectiveEndDate,
            TotalDurationDays = totalDurationDays,
            ElapsedDays = elapsedDays,
            RemainingDays = remainingDays,
            TimeUsagePercent = timeUsagePercent,
            IsTimeExpired = isTimeExpired,
            TimeHealthStatus = timeHealthStatus,
            TimeHealthStatusTitle = timeHealthStatusTitle,
            FinancialProgressPercent = financialProgressPercent,
            IsInsuranceOutpacingProgress = isOutpacing,
            OutpacingDeltaPercent = outpacingDeltaPercent,
            BurnRateInsightMessage = burnRateMessage
        };
    }

    /// <inheritdoc />
    public async Task<InsuranceEntryValidationResultDto> PreviewInsuranceEntryAsync(
        int contractId,
        decimal proposedAmount,
        int? excludeEntryId = null,
        CancellationToken cancellationToken = default)
    {
        var contract = await _context.ConstructionContracts
            .Include(c => c.InsuranceEntries)
            .FirstOrDefaultAsync(c => c.Id == contractId, cancellationToken);

        if (contract == null)
        {
            throw new InvalidOperationException($"قرارداد پیمانکاری با شناسه {contractId} یافت نشد.");
        }

        var previewCeilingRate = contract.TotalInsuranceRate > 0m
            ? contract.TotalInsuranceRate
            : (contract.ContractorInsuranceRate + contract.EmployerInsuranceRate);
        var previewComputedCeiling = (previewCeilingRate > 0m && contract.EffectiveContractAmount > 0m)
            ? Math.Round(contract.EffectiveContractAmount * (previewCeilingRate / 100m), 2, MidpointRounding.AwayFromZero)
            : 0m;
        var ceiling = previewComputedCeiling > 0m
            ? previewComputedCeiling
            : contract.TotalInsuranceCeilingAmount;
        var currentTotalUsed = contract.InsuranceEntries
            .Where(e => !excludeEntryId.HasValue || e.Id != excludeEntryId.Value)
            .Sum(e => e.DeclaredInsuranceAmount);

        var newTotalUsed = currentTotalUsed + proposedAmount;
        var newRemaining = ceiling - newTotalUsed;
        var newUsagePercent = ceiling > 0
            ? Math.Round((newTotalUsed / ceiling) * 100m, 2, MidpointRounding.AwayFromZero)
            : 0m;

        var willExceed = ceiling > 0 && newTotalUsed > ceiling;
        var exceedAmount = willExceed ? (newTotalUsed - ceiling) : 0m;

        string? warningMsg = null;
        if (willExceed)
        {
            var ceilingRateStr = contract.TotalInsuranceRate.ToString("0.#");
            warningMsg = $"ثبت این مبلغ باعث عبور از سقف {ceilingRateStr}٪ بیمه قرارداد به میزان {exceedAmount:N0} ریال می‌شود.";
        }

        return new InsuranceEntryValidationResultDto
        {
            TotalInsuranceCeiling = ceiling,
            CurrentTotalUsed = currentTotalUsed,
            ProposedAmount = proposedAmount,
            NewTotalUsed = newTotalUsed,
            NewRemainingRialCredit = newRemaining,
            NewUsagePercent = newUsagePercent,
            WillExceedCeiling = willExceed,
            ExceedAmount = exceedAmount,
            RequiresAcknowledgment = willExceed,
            WarningMessage = warningMsg
        };
    }

    /// <inheritdoc />
    public async Task<List<ContractInsuranceEntry>> GetInsuranceEntriesAsync(
        int contractId,
        CancellationToken cancellationToken = default)
    {
        return await _context.ContractInsuranceEntries
            .AsNoTracking()
            .Where(e => e.ConstructionContractId == contractId)
            .OrderByDescending(e => e.JalaliYear)
            .ThenByDescending(e => e.JalaliMonth)
            .ToListAsync(cancellationToken);
    }
}
