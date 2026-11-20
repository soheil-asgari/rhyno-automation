using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using OfficeAutomation.Modules.Contracting.Domain.Enums;

namespace OfficeAutomation.Modules.Contracting.Domain.Entities;

/// <summary>
/// اصلاحیه، الحاقیه، ابلاغ افزایش/کاهش مقادیر (۲۵٪) یا تمدید مدت پیمان
/// </summary>
public class ConstructionContractAmendment
{
    public int Id { get; set; }

    public int ConstructionContractId { get; set; }

    public ConstructionContract? ConstructionContract { get; set; }

    /// <summary>شماره الحاقیه یا اصلاحیه</summary>
    [Required]
    [StringLength(50)]
    public string AmendmentNumber { get; set; } = string.Empty;

    /// <summary>عنوان تغییر یا الحاقیه</summary>
    [Required]
    [StringLength(200)]
    public string Title { get; set; } = string.Empty;

    /// <summary>نوع الحاقیه / دستور تغییر کار</summary>
    public AmendmentType Type { get; set; } = AmendmentType.ScopeChange;

    /// <summary>تاریخ ابلاغ یا امضای الحاقیه</summary>
    public DateTime SignDate { get; set; }

    /// <summary>میزان تغییر مبلغ (می‌تواند مثبت یا منفی باشد)</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal AmountDelta { get; set; }

    /// <summary>میزان تغییر مدت به روز (مثبت جهت تمدید، منفی یا صفر)</summary>
    public int DurationDeltaDays { get; set; }

    /// <summary>تاریخ پایان موثر جدید پس از اعمال تمدید</summary>
    public DateTime? NewEffectiveEndDate { get; set; }

    /// <summary>آیا به تایید نهایی کارفرما و دستگاه نظارت رسیده است؟</summary>
    public bool IsApproved { get; set; }

    /// <summary>مسیر فایل ضمیمه صورت‌جلسه یا ابلاغیه</summary>
    [StringLength(500)]
    public string? AttachmentPath { get; set; }

    /// <summary>توضیحات و علل تغییرات</summary>
    [StringLength(1000)]
    public string? Description { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
