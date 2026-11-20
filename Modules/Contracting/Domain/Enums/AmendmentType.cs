namespace OfficeAutomation.Modules.Contracting.Domain.Enums;

/// <summary>
/// نوع اصلاحیه، الحاقیه یا تغییر مدت/مبلغ پیمان
/// </summary>
public enum AmendmentType
{
    /// <summary>افزایش مبلغ پیمان (تا سقف ۲۵٪ ماده ۲۹)</summary>
    FinancialIncrease = 1,

    /// <summary>کاهش مبلغ پیمان (تا سقف ۲۵٪ ماده ۲۹)</summary>
    FinancialDecrease = 2,

    /// <summary>تمدید مدت پیمان (مجاز / غیرمجاز)</summary>
    TimeExtension = 3,

    /// <summary>افزایش/کاهش همزمان مبلغ و مدت پیمان</summary>
    CombinedFinancialAndTime = 4,

    /// <summary>تغییر مقادیر و احجام کار / تغییر مشخصات فنی</summary>
    ScopeChange = 5
}
