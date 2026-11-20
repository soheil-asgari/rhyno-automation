namespace OfficeAutomation.Modules.Contracting.Domain.Enums;

/// <summary>
/// وضعیت تعهد و انطباق بند یا ماده قرارداد
/// </summary>
public enum ContractClauseStatus
{
    /// <summary>فعال / جاری</summary>
    Active = 1,

    /// <summary>در انتظار اقدام یا سررسید</summary>
    PendingAction = 2,

    /// <summary>رعایت‌شده و انجام‌یافته</summary>
    Compliant = 3,

    /// <summary>نقض‌شده یا عدم انطباق</summary>
    Breached = 4,

    /// <summary>اسقاط‌شده یا صرف‌نظر شده</summary>
    Waived = 5
}
