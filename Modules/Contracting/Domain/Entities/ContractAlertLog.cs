using System.ComponentModel.DataAnnotations;
using OfficeAutomation.Modules.Contracting.Domain.Enums;

namespace OfficeAutomation.Modules.Contracting.Domain.Entities;

/// <summary>
/// ثبت وقایع و تاریخچه پیام‌ها/هشدارهای ارسال‌شده قرارداد پیمانکاری جهت ردیابی و جلوگیری از تکرار
/// </summary>
public class ContractAlertLog
{
    public int Id { get; set; }

    public int ConstructionContractId { get; set; }

    public ConstructionContract? ConstructionContract { get; set; }

    /// <summary>شناسه اشتراک مربوطه (در صورت وجود)</summary>
    public int? SubscriptionId { get; set; }

    public ContractAlertSubscription? Subscription { get; set; }

    /// <summary>شناسه کاربر دریافت‌کننده (اختیاری)</summary>
    [StringLength(450)]
    public string? UserId { get; set; }

    /// <summary>شماره موبایل دریافت‌کننده</summary>
    [StringLength(30)]
    public string? MobileNumber { get; set; }

    /// <summary>نوع سنجه هشدار</summary>
    public AlertMetricType MetricType { get; set; }

    /// <summary>کلید یکتای آستانه جهت جلوگیری از ارسال تکراری (مثال: RIAL_90, DAYS_10, OVERRUN_2026_11)</summary>
    [Required]
    [StringLength(100)]
    public string ThresholdKey { get; set; } = string.Empty;

    /// <summary>کانال ارسال هشدار</summary>
    public AlertChannel Channel { get; set; }

    /// <summary>متن پیام ارسال‌شده</summary>
    [Required]
    [StringLength(1000)]
    public string MessageBody { get; set; } = string.Empty;

    /// <summary>وضعیت موفقیت ارسال</summary>
    public bool IsSuccess { get; set; }

    /// <summary>پاسخ سرویس‌دهنده پیامک یا سیستم اعلان</summary>
    [StringLength(1000)]
    public string? ProviderResponse { get; set; }

    public DateTime SentAtUtc { get; set; } = DateTime.UtcNow;
}
