using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using OfficeAutomation.Modules.Contracting.Domain.Enums;

namespace OfficeAutomation.Modules.Contracting.Domain.Entities;

/// <summary>
/// دفتر کل لیست‌های ماهانه بیمه ارسالی به تامین اجتماعی (Monthly Insurance List Ledger)
/// </summary>
public class ContractInsuranceEntry
{
    public int Id { get; set; }

    public int ConstructionContractId { get; set; }

    public ConstructionContract? ConstructionContract { get; set; }

    /// <summary>سال شمسی لیست (مثال: ۱۴۰۵)</summary>
    public int JalaliYear { get; set; }

    /// <summary>ماه شمسی لیست (۱ الی ۱۲)</summary>
    public int JalaliMonth { get; set; }

    /// <summary>برچسب دوره (مثال: 1405/08)</summary>
    [Required]
    [StringLength(20)]
    public string PeriodLabel { get; set; } = string.Empty;

    /// <summary>شماره قبض / شناسه پرداخت تامین اجتماعی</summary>
    [StringLength(50)]
    public string? ListReceiptNumber { get; set; }

    /// <summary>تعداد پرسنل بیمه‌شده در لیست این ماه کارگاه</summary>
    public int InsuredPersonnelCount { get; set; }

    /// <summary>جمع ناخالص دستمزد مشمول بیمه مندرج در لیست (ریال)</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalInsurableWages { get; set; }

    /// <summary>مبلغ حق بیمه لیست لحاظ‌شده در سهم اعتبار پیمان (ریال)</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal DeclaredInsuranceAmount { get; set; }

    /// <summary>تاریخ پرداخت فیش حق بیمه</summary>
    public DateTime? PaidDate { get; set; }

    /// <summary>وضعیت قبولی و پرداخت لیست بیمه</summary>
    public InsuranceEntryStatus Status { get; set; } = InsuranceEntryStatus.Draft;

    /// <summary>آیا اضافه مصرف یا مازاد بر سقف تایید شده است؟</summary>
    public bool IsOverrunAcknowledged { get; set; }

    /// <summary>مبلغ مازاد سقف اعتبار بیمه در زمان ثبت این لیست (ریال)</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal OverrunAmountAtEntry { get; set; }

    /// <summary>مسیر فایل رسید یا قبض پرداخت تامین اجتماعی</summary>
    [StringLength(500)]
    public string? ReceiptFilePath { get; set; }

    /// <summary>یادداشت‌ها</summary>
    [StringLength(1000)]
    public string? Notes { get; set; }

    /// <summary>شناسه کاربر ثبت‌کننده لیست</summary>
    [StringLength(450)]
    public string? CreatedByUserId { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
