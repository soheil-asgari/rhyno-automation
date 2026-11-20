namespace OfficeAutomation.Modules.Contracting.Domain.Enums;

/// <summary>
/// دسته‌بندی موضوعی بندها و مواد قرارداد پیمانکاری
/// </summary>
public enum ContractClauseCategory
{
    /// <summary>عمومی و تعاریف</summary>
    General = 1,

    /// <summary>مالی و پرداخت‌ها</summary>
    Financial = 2,

    /// <summary>بیمه تامین اجتماعی و مالیات</summary>
    InsuranceAndTax = 3,

    /// <summary>فنی، مشخصات و استانداردها</summary>
    Technical = 4,

    /// <summary>زمان‌بندی، تاخیرات مجاز/غیرمجاز و خسارات</summary>
    TimelineAndPenalties = 5,

    /// <summary>ایمنی، بهداشت حرفه‌ای و محیط زیست (HSE)</summary>
    HSE = 6,

    /// <summary>تضامین، ضمانت‌نامه‌ها و کسور وجه‌الضمان</summary>
    Guarantees = 7,

    /// <summary>تحویل موقت، قطعی و صورت‌جلسات</summary>
    Deliverables = 8
}
