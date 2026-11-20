using System.Globalization;
using OfficeAutomation.Modules.Contracting.Application.DTOs;
using OfficeAutomation.Modules.Contracting.Domain.Entities;

namespace OfficeAutomation.Modules.Contracting.Application.Services;

/// <summary>
/// پیاده‌سازی سازنده پیام‌های هشداری فارسی طبق تمپلیت‌های الزامی پروژه
/// </summary>
public class ContractingAlertMessageBuilder : IContractingAlertMessageBuilder
{
    private static readonly PersianCalendar PersianCalendar = new();

    /// <inheritdoc />
    public string BuildRialThresholdMessage(ConstructionContract contract, ContractInsuranceCreditSummaryDto creditSummary)
    {
        var totalInsuranceRate = contract.TotalInsuranceRate.ToString("0.#");
        var ceilingRial = creditSummary.TotalInsuranceCeiling.ToString("N0");
        var usagePercent = creditSummary.RialUsagePercent.ToString("0.#");
        var remainingRial = creditSummary.RemainingRialCredit.ToString("N0");

        return $"هشدار اعتبار بیمه | پروژه «{contract.ProjectName}» (ردیف پیمان {contract.ContractRowCode}): از {totalInsuranceRate}% سقف بیمه قرارداد ({ceilingRial} ریال)، تاکنون {usagePercent}% مصرف شده است. مانده اعتبار ریالی: {remainingRial} ریال.";
    }

    /// <inheritdoc />
    public string BuildRialOverrunMessage(ConstructionContract contract, ContractInsuranceCreditSummaryDto creditSummary)
    {
        var usagePercent = creditSummary.RialUsagePercent.ToString("0.#");
        var overrunRial = creditSummary.OverrunAmount.ToString("N0");

        return $"هشدار بحرانی عبور از سقف بیمه | پروژه «{contract.ProjectName}»: مصرف بیمه به {usagePercent}% رسید و {overrunRial} ریال بیشتر از سقف قرارداد است.";
    }

    /// <inheritdoc />
    public string BuildTimeRemainingMessage(ConstructionContract contract, int remainingDays)
    {
        var effectiveEnd = contract.EffectiveEndDate ?? contract.InitialEndDate;
        var endDateJalali = ToJalaliDate(effectiveEnd);

        return $"هشدار اعتبار زمانی | پروژه «{contract.ProjectName}» (ردیف پیمان {contract.ContractRowCode}): {remainingDays} روز دیگر اعتبار زمانی این ردیف پیمان (تا تاریخ {endDateJalali}) به پایان می‌رسد.";
    }

    /// <inheritdoc />
    public string BuildTimeExpiredMessage(ConstructionContract contract, int overdueDays)
    {
        var effectiveEnd = contract.EffectiveEndDate ?? contract.InitialEndDate;
        var endDateJalali = ToJalaliDate(effectiveEnd);

        return $"هشدار انقضای ردیف پیمان | پروژه «{contract.ProjectName}»: اعتبار زمانی ردیف پیمان در تاریخ {endDateJalali} به پایان رسیده است ({overdueDays} روز گذشته).";
    }

    /// <inheritdoc />
    public string ToJalaliDate(DateTime? dateTime)
    {
        if (!dateTime.HasValue)
        {
            return "نامشخص";
        }

        try
        {
            var dt = dateTime.Value;
            var year = PersianCalendar.GetYear(dt);
            var month = PersianCalendar.GetMonth(dt);
            var day = PersianCalendar.GetDayOfMonth(dt);
            return $"{year:0000}/{month:00}/{day:00}";
        }
        catch
        {
            return dateTime.Value.ToString("yyyy/MM/dd");
        }
    }
}
