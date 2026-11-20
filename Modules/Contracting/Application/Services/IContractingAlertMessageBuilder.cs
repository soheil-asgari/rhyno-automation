using OfficeAutomation.Modules.Contracting.Application.DTOs;
using OfficeAutomation.Modules.Contracting.Domain.Entities;

namespace OfficeAutomation.Modules.Contracting.Application.Services;

/// <summary>
/// سازنده پیام‌های هشدار متنی و پیامکی با فرمت استاندارد فارسی، ارقام تفکیک‌شده و تاریخ‌های شمسی
/// </summary>
public interface IContractingAlertMessageBuilder
{
    /// <summary>
    /// قالب هشدار آستانه مصرف ریالی بیمه
    /// </summary>
    string BuildRialThresholdMessage(ConstructionContract contract, ContractInsuranceCreditSummaryDto creditSummary);

    /// <summary>
    /// قالب هشدار بحرانی عبور از سقف مجاز بیمه (Overrun)
    /// </summary>
    string BuildRialOverrunMessage(ConstructionContract contract, ContractInsuranceCreditSummaryDto creditSummary);

    /// <summary>
    /// قالب هشدار روزهای باقیمانده تا پایان اعتبار زمانی ردیف پیمان
    /// </summary>
    string BuildTimeRemainingMessage(ConstructionContract contract, int remainingDays);

    /// <summary>
    /// قالب هشدار انقضای مدت ردیف پیمان بدون تمدید
    /// </summary>
    string BuildTimeExpiredMessage(ConstructionContract contract, int overdueDays);

    /// <summary>
    /// تبدیل تاریخ میلادی به رشته تاریخ جلالی (شمسی) به فرمت YYYY/MM/DD
    /// </summary>
    string ToJalaliDate(DateTime? dateTime);
}
