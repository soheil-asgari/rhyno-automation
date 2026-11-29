namespace OfficeAutomation.Modules.Contracting.Application.DTOs;

/// <summary>
/// وضعیت سلامت مصرف اعتبار ریالی بیمه پیمان
/// </summary>
public enum ContractCreditHealthStatus
{
    /// <summary>وضعیت مطلوب (کمتر از ۷۵٪)</summary>
    Healthy = 1,

    /// <summary>آستانه هشدار (۷۵٪ الی ۸۹.۹٪)</summary>
    Warning = 2,

    /// <summary>وضعیت بحرانی (۹۰٪ الی ۱۰۰٪)</summary>
    Critical = 3,

    /// <summary>اضافه مصرف مازاد بر سقف (بیش از ۱۰۰٪)</summary>
    Overrun = 4
}

/// <summary>
/// وضعیت سلامت زمانی و مهلت پیمان
/// </summary>
public enum ContractTimeHealthStatus
{
    /// <summary>وضعیت مناسب (بیش از ۳۰ روز باقیمانده)</summary>
    Healthy = 1,

    /// <summary>هشدار سررسید (۱۱ الی ۳۰ روز باقیمانده)</summary>
    Warning = 2,

    /// <summary>بحران انقضا (۱ الی ۱۰ روز باقیمانده)</summary>
    Critical = 3,

    /// <summary>منقضی‌شده (۰ یا منفی)</summary>
    Expired = 4
}

/// <summary>
/// خلاصه وضعیت و مانده اعتبار ریالی و زمانی بیمه تامین اجتماعی و انطباق پیشرفت کار
/// </summary>
public class ContractInsuranceCreditSummaryDto
{
    public int ContractId { get; set; }
    public string ContractNumber { get; set; } = string.Empty;
    public string ContractTitle { get; set; } = string.Empty;

    // ── Rial Credit ──────────────────────────────────────────────────────

    /// <summary>سقف ریالی مجاز بیمه (۶.۶٪ ریالی پیمان)</summary>
    public decimal TotalInsuranceCeiling { get; set; }

    /// <summary>نام مستعار سقف ریالی مجاز بیمه</summary>
    public decimal TotalInsuranceCeilingAmount => TotalInsuranceCeiling;

    /// <summary>نام مستعار سقف اعتبار ریالی بیمه (سازگاری با ویو کاک‌پیت)</summary>
    public decimal TotalInsuranceCreditLimit => TotalInsuranceCeiling;

    /// <summary>مجموع حق بیمه ارسالی تاکنون (جمع ردیف‌های لیست ماهانه)</summary>
    public decimal TotalUsedInsurance { get; set; }

    /// <summary>نام مستعار مجموع حق بیمه ارسالی تاکنون</summary>
    public decimal TotalUsedInsuranceAmount => TotalUsedInsurance;

    /// <summary>نام مستعار مبلغ بیمه مصرف‌شده</summary>
    public decimal UsedInsuranceAmount => TotalUsedInsurance;

    /// <summary>مانده اعتبار ریالی بیمه</summary>
    public decimal RemainingRialCredit { get; set; }

    /// <summary>نام مستعار مانده اعتبار ریالی بیمه</summary>
    public decimal RemainingInsuranceCredit => RemainingRialCredit;

    /// <summary>نام مستعار مانده اعتبار ریالی بیمه (TotalInsuranceCreditLimit - UsedInsuranceAmount)</summary>
    public decimal RemainingInsuranceRial => TotalInsuranceCeiling - TotalUsedInsurance;

    /// <summary>درصد مصرف اعتبار ریالی بیمه (۰ الی ۱۰۰٪+)</summary>
    public decimal RialUsagePercent { get; set; }

    /// <summary>آیا از سقف ریالی مجاز عبور کرده است؟</summary>
    public bool IsOverrun { get; set; }

    /// <summary>مبلغ اضافه مصرف مازاد بر سقف (ریال)</summary>
    public decimal OverrunAmount { get; set; }

    /// <summary>وضعیت سلامت مصرف اعتبار ریالی</summary>
    public ContractCreditHealthStatus HealthStatus { get; set; }

    /// <summary>عنوان فارسی وضعیت سلامت اعتبار ریالی</summary>
    public string HealthStatusTitle { get; set; } = string.Empty;

    // ── Time Credit ──────────────────────────────────────────────────────

    /// <summary>تاریخ شروع رسمی پیمان / تحویل زمین</summary>
    public DateTime? StartDate { get; set; }

    /// <summary>تاریخ پایان موثر پیمان با احتساب تمدیدهای مجاز</summary>
    public DateTime? EffectiveEndDate { get; set; }

    /// <summary>کل مدت پیمان به روز</summary>
    public int TotalDurationDays { get; set; }

    /// <summary>مدت سپری‌شده از پیمان به روز</summary>
    public int ElapsedDays { get; set; }

    /// <summary>روزهای باقیمانده تا پایان مهلت پیمان</summary>
    public int RemainingDays { get; set; }

    /// <summary>درصد سپری‌شده از زمان پیمان</summary>
    public decimal TimeUsagePercent { get; set; }

    /// <summary>آیا مهلت زمانی پیمان منقضی شده است؟</summary>
    public bool IsTimeExpired { get; set; }

    /// <summary>وضعیت سلامت زمانی پیمان</summary>
    public ContractTimeHealthStatus TimeHealthStatus { get; set; }

    /// <summary>عنوان فارسی وضعیت سلامت زمانی</summary>
    public string TimeHealthStatusTitle { get; set; } = string.Empty;

    // ── Burn-Rate Insight ────────────────────────────────────────────────

    /// <summary>درصد پیشرفت مالی / ریالی مصوب (مجموع صورت‌وضعیت‌های تاییدشده نسبت به مبلغ موثر پیمان)</summary>
    public decimal FinancialProgressPercent { get; set; }

    /// <summary>آیا روند مصرف بیمه از پیشرفت فیزیکی/مالی به میزان بیش از ۱۵٪ جلوتر است؟</summary>
    public bool IsInsuranceOutpacingProgress { get; set; }

    /// <summary>نام‌های مستعار جهت سازگاری کامل با ویوها و سرویس‌ها</summary>
    public bool IsInsurancePacingAhead => IsInsuranceOutpacingProgress;
    public bool IsInsuranceOutpacing => IsInsuranceOutpacingProgress;

    /// <summary>میزان اختلاف مصرف بیمه با پیشرفت مالی (درصد)</summary>
    public decimal OutpacingDeltaPercent { get; set; }

    /// <summary>پیام تحلیلی و هشدار سرعت مصرف بیمه (Burn-Rate Insight)</summary>
    public string? BurnRateInsightMessage { get; set; }
}
