using System.ComponentModel.DataAnnotations;
using OfficeAutomation.Models;
using OfficeAutomation.Modules.Contracting.Domain.Enums;

namespace OfficeAutomation.Modules.Contracting.Domain.Entities;

/// <summary>
/// اشتراک و تنظیمات هشدارهای هوشمند برای یک قرارداد پیمانکاری
/// </summary>
public class ContractAlertSubscription
{
    public int Id { get; set; }

    public int ConstructionContractId { get; set; }

    public ConstructionContract? ConstructionContract { get; set; }

    /// <summary>شناسه کاربر سیستم در صورت عضویت</summary>
    [StringLength(450)]
    public string? UserId { get; set; }

    public User? User { get; set; }

    /// <summary>نام و نام خانوادگی گیرنده اعلان</summary>
    [Required]
    [StringLength(150)]
    public string RecipientFullName { get; set; } = string.Empty;

    /// <summary>شماره موبایل جهت دریافت پیامک</summary>
    [Required]
    [StringLength(30)]
    public string MobileNumber { get; set; } = string.Empty;

    /// <summary>کانال ارسال هشدار</summary>
    public AlertChannel Channel { get; set; } = AlertChannel.Both;

    /// <summary>حدود آستانه درصد مصرف ریالی بیمه به صورت CSV (پیش‌فرض: 75,85,90,95,100)</summary>
    [Required]
    [StringLength(100)]
    public string RialWarningThresholdsCsv { get; set; } = "75,85,90,95,100";

    /// <summary>حدود آستانه روزهای باقیمانده به پایان پیمان/بیمه به صورت CSV (پیش‌فرض: 30,15,10,5,1,0)</summary>
    [Required]
    [StringLength(100)]
    public string DaysWarningThresholdsCsv { get; set; } = "30,15,10,5,1,0";

    /// <summary>آیا در صورت وقوع اضافه مصرف بیمه بلافاصله اطلاع داده شود؟</summary>
    public bool NotifyOnOverrun { get; set; } = true;

    /// <summary>آیا این اشتراک فعال است؟</summary>
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public List<ContractAlertLog> AlertLogs { get; set; } = [];
}
