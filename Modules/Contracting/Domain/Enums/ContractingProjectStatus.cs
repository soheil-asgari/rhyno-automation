namespace OfficeAutomation.Modules.Contracting.Domain.Enums;

/// <summary>
/// وضعیت چرخه عمر قرارداد پیمانکاری ساختمانی
/// </summary>
public enum ContractingProjectStatus
{
    /// <summary>پیش‌نویس</summary>
    Draft = 0,

    /// <summary>فعال و در حال اجرا</summary>
    Active = 1,

    /// <summary>معلق / متوقف</summary>
    Suspended = 2,

    /// <summary>تحویل موقت</summary>
    TemporarilyHandedOver = 3,

    /// <summary>تحویل قطعی</summary>
    FinallyHandedOver = 4,

    /// <summary>مختومه</summary>
    Closed = 5,

    /// <summary>فسخ یا خاتمه پیمان</summary>
    Terminated = 6
}
