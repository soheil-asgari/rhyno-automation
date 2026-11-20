using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using OfficeAutomation.Models;
using OfficeAutomation.Modules.Contracting.Domain.Enums;

namespace OfficeAutomation.Modules.Contracting.Domain.Entities;

/// <summary>
/// قرارداد پیمانکاری ساختمانی (پیمانکار، کارفرما، کارگاه و شاخص‌های ماده ۳۸ تامین اجتماعی)
/// </summary>
public class ConstructionContract
{
    public int Id { get; set; }

    /// <summary>شماره یکتا قرارداد در سیستم (یکتا در سطح هر مستأجر)</summary>
    [Required]
    [StringLength(100)]
    public string ContractNumber { get; set; } = string.Empty;

    /// <summary>عنوان موضوع پیمان</summary>
    [Required]
    [StringLength(250)]
    public string Title { get; set; } = string.Empty;

    /// <summary>نام پروژه ساختمانی / عمرانی</summary>
    [Required]
    [StringLength(200)]
    public string ProjectName { get; set; } = string.Empty;

    /// <summary>موقعیت و آدرس کارگاه پروژه</summary>
    [StringLength(300)]
    public string? ProjectLocation { get; set; }

    /// <summary>شناسه کارفرما (ارجاع به جدول کارفرمایان سیستم)</summary>
    public int? EmployerId { get; set; }

    public Employer? Employer { get; set; }

    /// <summary>نام کارفرما / دستگاه اجرایی</summary>
    [Required]
    [StringLength(150)]
    public string EmployerName { get; set; } = string.Empty;

    /// <summary>شناسه / کد ملی کارفرما</summary>
    [StringLength(50)]
    public string? EmployerNationalId { get; set; }

    /// <summary>کد کارگاه ۱۰ رقمی تامین اجتماعی</summary>
    [Required]
    [StringLength(20)]
    public string WorkshopCode { get; set; } = string.Empty;

    /// <summary>ردیف پیمان ۳ رقمی تامین اجتماعی</summary>
    [Required]
    [StringLength(10)]
    public string ContractRowCode { get; set; } = string.Empty;

    /// <summary>کد تفصیلی پروژه در سیستم راهکاران</summary>
    [StringLength(50)]
    public string? RahkaranDetailCode { get; set; }

    /// <summary>شماره یا شناسه قرارداد متناظر در سیستم راهکاران</summary>
    [StringLength(50)]
    public string? RahkaranContractCode { get; set; }

    /// <summary>وضعیت چرخه عمر پروژه</summary>
    public ContractingProjectStatus Status { get; set; } = ContractingProjectStatus.Draft;

    // ── Timeline (Stored UTC, Rendered Jalali) ───────────────────────────

    /// <summary>تاریخ امضا یا ابلاغ قرارداد</summary>
    public DateTime? SignDate { get; set; }

    /// <summary>تاریخ تحویل زمین / شروع رسمی پیمان</summary>
    public DateTime? LandHandoverDate { get; set; }

    /// <summary>تاریخ خاتمه اولیه پیمان طبق قرارداد</summary>
    public DateTime? InitialEndDate { get; set; }

    /// <summary>تاریخ خاتمه موثر و جاری پیمان (با احتساب تمدیدهای مجاز)</summary>
    public DateTime? EffectiveEndDate { get; set; }

    /// <summary>مدت اولیه پیمان به روز</summary>
    public int? InitialDurationDays { get; set; }

    // ── Financials & Rates ────────────────────────────────────────────────

    /// <summary>مبلغ اولیه پیمان (ریال)</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal InitialContractAmount { get; set; }

    /// <summary>مجموع تغییرات مبلغ ناشی از الحاقیه‌ها و اصلاحیه‌های مصوب (ریال)</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal ApprovedAmendmentsDelta { get; set; }

    /// <summary>مبلغ موثر و نهایی پیمان (ریال)</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal EffectiveContractAmount { get; set; }

    /// <summary>نوع پیمان از نظر محاسبه حق بیمه ماده ۳۸</summary>
    public ContractingInsuranceType InsuranceType { get; set; } = ContractingInsuranceType.CivilConstruction_6_6;

    /// <summary>نرخ سهم بیمه پیمانکار (درصد، پیش‌فرض ۱.۶٪)</summary>
    [Column(TypeName = "decimal(6,3)")]
    public decimal ContractorInsuranceRate { get; set; } = 1.600m;

    /// <summary>نرخ سهم بیمه کارفرما (درصد، پیش‌فرض ۵.۰٪)</summary>
    [Column(TypeName = "decimal(6,3)")]
    public decimal EmployerInsuranceRate { get; set; } = 5.000m;

    /// <summary>نرخ کل حق بیمه ماده ۳۸ (درصد، پیش‌فرض ۶.۶٪)</summary>
    [Column(TypeName = "decimal(6,3)")]
    public decimal TotalInsuranceRate { get; set; } = 6.600m;

    /// <summary>نرخ سپرده حسن انجام کار (درصد، پیش‌فرض ۱۰.۰٪)</summary>
    [Column(TypeName = "decimal(6,3)")]
    public decimal GoodPerformanceRetentionRate { get; set; } = 10.000m;

    /// <summary>نرخ مالیات بر ارزش افزوده (درصد، پیش‌فرض ۱۰.۰٪)</summary>
    [Column(TypeName = "decimal(6,3)")]
    public decimal VatRate { get; set; } = 10.000m;

    /// <summary>نرخ پیش‌پرداخت پیمان (درصد، پیش‌فرض ۰.۰٪)</summary>
    [Column(TypeName = "decimal(6,3)")]
    public decimal AdvancePaymentRate { get; set; } = 0.000m;

    /// <summary>مبلغ کل پیش‌پرداخت مصوب (ریال)</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal AdvancePaymentAmount { get; set; }

    // ── Cached Calculated Fields ──────────────────────────────────────────

    /// <summary>مبلغ کل سهم بیمه پیمانکار (محاسبه‌شده بر مبنای مبلغ موثر پیمان)</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal ContractorInsuranceAmount { get; set; }

    /// <summary>مبلغ سهم سپرده بیمه کارفرما (۵٪)</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal EmployerInsuranceAmount { get; set; }

    /// <summary>سقف ریالی مجاز ارسال لیست بیمه در طول پیمان</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalInsuranceCeilingAmount { get; set; }

    /// <summary>مبلغ کل سپرده حسن انجام کار مکسوره (۱۰٪)</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal GoodPerformanceRetentionAmount { get; set; }

    /// <summary>مبلغ کل ارزش افزوده پیمان</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal VatAmount { get; set; }

    /// <summary>مبلغ نهایی پیمان با احتساب مالیات بر ارزش افزوده</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalAmountWithVat { get; set; }

    // ── Clearance & Audit ─────────────────────────────────────────────────

    /// <summary>آیا مفاصاحساب ماده ۳۸ تامین اجتماعی اخذ شده است؟</summary>
    public bool HasArticle38Clearance { get; set; }

    /// <summary>شماره نامه / گواهی مفاصاحساب تامین اجتماعی</summary>
    [StringLength(100)]
    public string? ClearanceNumber { get; set; }

    /// <summary>تاریخ صدور مفاصاحساب تامین اجتماعی</summary>
    public DateTime? ClearanceDate { get; set; }

    /// <summary>یادداشت‌ها و توضیحات کلی پیمان</summary>
    [StringLength(2000)]
    public string? Notes { get; set; }

    /// <summary>شناسه کاربر ثبت‌کننده</summary>
    [StringLength(450)]
    public string? CreatedByUserId { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAtUtc { get; set; }

    public bool IsDeleted { get; set; }

    // ── Navigation Collections ────────────────────────────────────────────

    public List<ConstructionContractClause> Clauses { get; set; } = [];
    public List<ConstructionContractAmendment> Amendments { get; set; } = [];
    public List<ContractInsuranceEntry> InsuranceEntries { get; set; } = [];
    public List<ContractProgressStatement> ProgressStatements { get; set; } = [];
    public List<ContractGuaranteeItem> GuaranteeItems { get; set; } = [];
    public List<ContractAlertSubscription> AlertSubscriptions { get; set; } = [];
    public List<ContractAlertLog> AlertLogs { get; set; } = [];
}
