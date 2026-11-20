using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OfficeAutomation.Modules.Contracting.Domain.Entities;

/// <summary>
/// صورت‌وضعیت‌های کارکرد، تعدیل و قطعی (همگام‌شده از راهکاران یا ثبت دستی)
/// </summary>
public class ContractProgressStatement
{
    public int Id { get; set; }

    public int ConstructionContractId { get; set; }

    public ConstructionContract? ConstructionContract { get; set; }

    /// <summary>سیستم مبدا ثبت داده (Rahkaran یا Manual)</summary>
    [Required]
    [StringLength(50)]
    public string SourceSystem { get; set; } = "Manual";

    /// <summary>شناسه صورت‌وضعیت در سیستم راهکاران</summary>
    [StringLength(100)]
    public string? ExternalStatementId { get; set; }

    /// <summary>شماره صورت‌وضعیت (مثال: ۱، ۲، ۳ یا قطعی)</summary>
    [Required]
    [StringLength(50)]
    public string StatementNumber { get; set; } = string.Empty;

    /// <summary>نوع صورت‌وضعیت (موقت / تعدیل / قطعی)</summary>
    [Required]
    [StringLength(50)]
    public string StatementType { get; set; } = "موقت";

    /// <summary>تاریخ صورت‌وضعیت</summary>
    public DateTime StatementDate { get; set; }

    /// <summary>مبلغ ناخالص تجمعی کارکرد تا این دوره (ریال)</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal GrossCumulativeAmount { get; set; }

    /// <summary>مبلغ ناخالص کارکرد همین دوره (ریال)</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal CurrentPeriodGrossAmount { get; set; }

    /// <summary>مبلغ تاییدشده توسط مهندس مشاور / کارفرما (ریال)</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal ApprovedAmount { get; set; }

    /// <summary>کسر سپرده حسن انجام کار (معمولاً ۱۰٪ کارکرد دوره - ریال)</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal RetentionDeductionAmount { get; set; }

    /// <summary>کسر سهم سپرده بیمه نزد کارفرما (۵٪ ماده ۳۸ - ریال)</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal EmployerInsuranceWithheldAmount { get; set; }

    /// <summary>استهلاک پیش‌پرداخت در این صورت‌وضعیت (ریال)</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal AdvanceAmortizationAmount { get; set; }

    /// <summary>مالیات تکلیفی یا سایر کسورات قانونی و قراردادی (ریال)</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal TaxOrOtherDeductions { get; set; }

    /// <summary>مبلغ مالیات بر ارزش افزوده متعلقه صورت‌وضعیت (ریال)</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal VatAmount { get; set; }

    /// <summary>مبلغ خالص قابل پرداخت پس از اعمال کسور و ارزش افزوده (ریال)</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal NetPayableAmount { get; set; }

    /// <summary>شماره سند حسابداری ثبت‌شده در راهکاران</summary>
    [StringLength(50)]
    public string? RahkaranVoucherNumber { get; set; }

    /// <summary>تاریخ سند حسابداری راهکاران</summary>
    public DateTime? RahkaranVoucherDate { get; set; }

    /// <summary>آیا مغایرت مالی بین ثبت دستی و سند راهکاران وجود دارد؟</summary>
    public bool HasDiscrepancy { get; set; }

    /// <summary>شرح مغایرت‌های مالی یا سیستمی</summary>
    [StringLength(1000)]
    public string? DiscrepancyNotes { get; set; }

    /// <summary>تاریخ و زمان آخرین همگام‌سازی از راهکاران (UTC)</summary>
    public DateTime? LastSyncedAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
