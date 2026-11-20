using System.ComponentModel.DataAnnotations;
using OfficeAutomation.Modules.Contracting.Domain.Enums;

namespace OfficeAutomation.Modules.Contracting.Domain.Entities;

/// <summary>
/// مواد، بندها و تعهدات حقوقی/فنی قرارداد پیمانکاری
/// </summary>
public class ConstructionContractClause
{
    public int Id { get; set; }

    public int ConstructionContractId { get; set; }

    public ConstructionContract? ConstructionContract { get; set; }

    /// <summary>شماره ماده و بند (مثال: ماده ۴ بند ۲)</summary>
    [Required]
    [StringLength(50)]
    public string ClauseNumber { get; set; } = string.Empty;

    /// <summary>عنوان بند یا ماده</summary>
    [Required]
    [StringLength(200)]
    public string Title { get; set; } = string.Empty;

    /// <summary>دسته‌بندی موضوعی</summary>
    public ContractClauseCategory Category { get; set; } = ContractClauseCategory.General;

    /// <summary>متن کامل ماده یا بند قرارداد</summary>
    [Required]
    [StringLength(4000)]
    public string FullText { get; set; } = string.Empty;

    /// <summary>طرف متعهد (پیمانکار / کارفرما / مشترک)</summary>
    [Required]
    [StringLength(50)]
    public string ObligationOwner { get; set; } = "پیمانکار";

    /// <summary>مهلت سررسید انجام تعهد (اختیاری)</summary>
    public DateTime? DueDate { get; set; }

    /// <summary>وضعیت انطباق و اقدام تعهد</summary>
    public ContractClauseStatus Status { get; set; } = ContractClauseStatus.Active;

    /// <summary>یادداشت‌های انطباق و پیگیری‌های حقوقی/اجرایی</summary>
    [StringLength(1000)]
    public string? ComplianceNotes { get; set; }

    /// <summary>ترتیب نمایش</summary>
    public int SortOrder { get; set; }
}
