namespace OfficeAutomation.Modules.Contracting.Domain.Enums;

/// <summary>
/// سنجه و نوع شاخص هشدار قرارداد پیمانکاری
/// </summary>
public enum AlertMetricType
{
    /// <summary>درصد مصرف ریالی حق بیمه نسبت به سقف اعتبار پیمان</summary>
    InsuranceRialUsagePercent = 1,

    /// <summary>اضافه مصرف ریالی حق بیمه فراتر از سقف مصوب پیمان</summary>
    InsuranceRialOverrun = 2,

    /// <summary>روزهای باقیمانده تا پایان مهلت قانونی بیمه / پیمان</summary>
    InsuranceTimeRemainingDays = 3,

    /// <summary>انقضای مدت بیمه یا پایان پیمان بدون تمدید</summary>
    InsuranceTimeExpired = 4,

    /// <summary>سررسید یا انقضای ضمانت‌نامه بانکی</summary>
    GuaranteeExpiry = 5
}
