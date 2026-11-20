namespace OfficeAutomation.Modules.Contracting.Application.DTOs;

/// <summary>
/// خلاصه آماری داشبورد پیمانکاری و دیده‌بان پروژه‌های در معرض ریسک
/// </summary>
public class ContractingDashboardSummaryDto
{
    /// <summary>تعداد کل قراردادهای فعال</summary>
    public int TotalActiveContracts { get; set; }

    /// <summary>تعداد کل قراردادها</summary>
    public int TotalContractsCount { get; set; }

    /// <summary>نام مستعار تعداد کل قراردادهای فعال</summary>
    public int ActiveContractsCount => TotalActiveContracts;

    /// <summary>مجموع ارزش موثر قراردادها (ریال)</summary>
    public decimal TotalEffectiveContractValue { get; set; }

    /// <summary>نام مستعار مجموع ارزش موثر قراردادها</summary>
    public decimal TotalEffectiveContractsAmount => TotalEffectiveContractValue;

    /// <summary>مجموع سقف کل بیمه قراردادها (ریال)</summary>
    public decimal TotalInsuranceCeilingAmount { get; set; }

    /// <summary>مجموع کل بیمه مصرف‌شده (ریال)</summary>
    public decimal TotalUsedInsuranceAmount { get; set; }

    /// <summary>تعداد قراردادهای دارای اضافه مصرف</summary>
    public int OverrunContractsCount { get; set; }

    /// <summary>نام مستعار قراردادهای بحرانی بیمه</summary>
    public int CriticalInsuranceContractsCount => CriticalRialCreditContractsCount;

    /// <summary>تعداد قراردادهای در وضعیت بحرانی مصرف بیمه (بیشتر یا مساوی ۹۰٪ یا اضافه مصرف)</summary>
    public int CriticalRialCreditContractsCount { get; set; }

    /// <summary>تعداد قراردادهای در آستانه انقضا (کمتر از ۳۰ روز باقیمانده)</summary>
    public int ExpiringSoonContractsCount { get; set; }

    /// <summary>مجموع کل مانده اعتبار بیمه در کل پروژه‌ها (ریال)</summary>
    public decimal TotalRemainingInsuranceCredit { get; set; }

    /// <summary>دیده‌بان پروژه‌های دارای ریسک و بحران (مرتب‌شده بر اساس شدت ریسک)</summary>
    public List<ContractWatchlistItemDto> Watchlist { get; set; } = [];
}

/// <summary>
/// ردیف دیده‌بان قراردادهای در معرض ریسک
/// </summary>
public class ContractWatchlistItemDto
{
    public int ContractId { get; set; }
    public string ContractNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string ProjectName { get; set; } = string.Empty;
    public string EmployerName { get; set; } = string.Empty;
    public decimal EffectiveContractAmount { get; set; }
    public decimal TotalInsuranceCeiling { get; set; }
    public decimal TotalUsedInsurance { get; set; }
    public decimal RemainingRialCredit { get; set; }
    public decimal RialUsagePercent { get; set; }
    public ContractCreditHealthStatus RialHealthStatus { get; set; }
    public string RialHealthStatusTitle { get; set; } = string.Empty;
    public int RemainingDays { get; set; }
    public ContractTimeHealthStatus TimeHealthStatus { get; set; }
    public string TimeHealthStatusTitle { get; set; } = string.Empty;
    public bool IsInsuranceOutpacing { get; set; }
    public decimal OutpacingDeltaPercent { get; set; }
    public int RiskSeverityScore { get; set; }
}
