using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OfficeAutomation.Modules.Contracting.Domain.Entities;

/// <summary>
/// ضمانت‌نامه‌ها، تضامین و وثایق بانکی پیمانکاری ساختمانی
/// </summary>
public class ContractGuaranteeItem
{
    public int Id { get; set; }

    public int ConstructionContractId { get; set; }

    public ConstructionContract? ConstructionContract { get; set; }

    /// <summary>نوع ضمانت (حسن انجام تعهدات / پیش‌پرداخت / استرداد کسور وجه‌الضمان / شرکت در مناقصه)</summary>
    [Required]
    [StringLength(100)]
    public string GuaranteeType { get; set; } = string.Empty;

    /// <summary>بانک یا موسسه مالی صادرکننده</summary>
    [Required]
    [StringLength(150)]
    public string BankName { get; set; } = string.Empty;

    /// <summary>شماره سپام یا شناسه یکتای ضمانت‌نامه بانکی</summary>
    [Required]
    [StringLength(100)]
    public string GuaranteeNumber { get; set; } = string.Empty;

    /// <summary>مبلغ ریالی ضمانت‌نامه</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal Amount { get; set; }

    /// <summary>تاریخ صدور ضمانت‌نامه</summary>
    public DateTime IssueDate { get; set; }

    /// <summary>تاریخ سررسید یا انقضای ضمانت‌نامه</summary>
    public DateTime ExpiryDate { get; set; }

    /// <summary>وضعیت فعلی (فعال / تمدیدشده / آزادشده / ضبط‌شده)</summary>
    [Required]
    [StringLength(50)]
    public string Status { get; set; } = "Active";

    /// <summary>مسیر فایل اسکن ضمانت‌نامه</summary>
    [StringLength(500)]
    public string? AttachmentPath { get; set; }

    /// <summary>توضیحات و شرایط ضبط یا ابطال</summary>
    [StringLength(1000)]
    public string? Notes { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
