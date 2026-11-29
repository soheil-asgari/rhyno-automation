namespace OfficeAutomation.Modules.Contracting.Domain.Enums;

/// <summary>
/// برچسب‌های فارسی و کلاس‌های نمایشی وضعیت چرخه عمر پیمان‌کاری ساختمانی.
/// </summary>
public static class ContractingProjectStatusExtensions
{
    /// <summary>برچسب فارسی وضعیت پیمان.</summary>
    public static string ToPersianLabel(this ContractingProjectStatus status) => status switch
    {
        ContractingProjectStatus.Draft => "پیش‌نویس",
        ContractingProjectStatus.Active => "فعال",
        ContractingProjectStatus.Suspended => "تعلیق‌شده",
        ContractingProjectStatus.TemporarilyHandedOver => "تحویل موقت",
        ContractingProjectStatus.FinallyHandedOver => "تحویل قطعی",
        ContractingProjectStatus.Closed => "مختومه",
        ContractingProjectStatus.Terminated => "فسخ‌شده",
        _ => "نامشخص"
    };

    /// <summary>کلاس CSS نشان (badge) متناسب با وضعیت.</summary>
    public static string ToBadgeClass(this ContractingProjectStatus status) => status switch
    {
        ContractingProjectStatus.Active => "cnt-badge-healthy",
        ContractingProjectStatus.Draft => "cnt-badge-neutral",
        ContractingProjectStatus.Suspended => "cnt-badge-warning",
        ContractingProjectStatus.TemporarilyHandedOver => "cnt-badge-info",
        ContractingProjectStatus.FinallyHandedOver => "cnt-badge-healthy",
        ContractingProjectStatus.Closed => "cnt-badge-neutral",
        ContractingProjectStatus.Terminated => "cnt-badge-critical",
        _ => "cnt-badge-neutral"
    };
}
