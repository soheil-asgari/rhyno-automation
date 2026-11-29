namespace OfficeAutomation.Modules.Contracting.Domain.Enums;

/// <summary>
/// برچسب‌های فارسی و کلاس نشان (Badge) وضعیت ردیف لیست ماهانه بیمه
/// </summary>
public static class InsuranceEntryStatusExtensions
{
    public static string ToPersianLabel(this InsuranceEntryStatus status) => status switch
    {
        InsuranceEntryStatus.Draft => "پیش‌نویس",
        InsuranceEntryStatus.Submitted => "ارسال‌شده",
        InsuranceEntryStatus.Paid => "پرداخت‌شده",
        InsuranceEntryStatus.OverrunApproved => "مازاد تاییدشده",
        _ => "نامشخص"
    };

    public static string ToBadgeClass(this InsuranceEntryStatus status) => status switch
    {
        InsuranceEntryStatus.Draft => "bg-slate-100 text-slate-700 dark:bg-slate-700/50 dark:text-slate-300",
        InsuranceEntryStatus.Submitted => "bg-blue-100 text-blue-800 dark:bg-blue-900/40 dark:text-blue-300",
        InsuranceEntryStatus.Paid => "bg-emerald-100 text-emerald-800 dark:bg-emerald-900/40 dark:text-emerald-300",
        InsuranceEntryStatus.OverrunApproved => "bg-purple-100 text-purple-800 dark:bg-purple-900/40 dark:text-purple-300",
        _ => "bg-slate-100 text-slate-700 dark:bg-slate-700/50 dark:text-slate-300"
    };
}
