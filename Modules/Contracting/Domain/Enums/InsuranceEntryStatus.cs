namespace OfficeAutomation.Modules.Contracting.Domain.Enums;

/// <summary>
/// وضعیت پردازش و ثبت لیست ماهانه بیمه در سامانه تامین اجتماعی
/// </summary>
public enum InsuranceEntryStatus
{
    /// <summary>پیش‌نویس اولیه</summary>
    Draft = 1,

    /// <summary>ارسال‌شده به تامین اجتماعی</summary>
    Submitted = 2,

    /// <summary>پرداخت‌شده و نهایی</summary>
    Paid = 3,

    /// <summary>مازاد بر سقف اعتبار تاییدشده توسط مدیریت</summary>
    OverrunApproved = 4
}
