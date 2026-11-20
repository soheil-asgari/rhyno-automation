namespace OfficeAutomation.Modules.Contracting.Application.DTOs;

/// <summary>
/// سطر خام برگشتی از کوری یا ویوی صورت‌وضعیت‌های پیمانکاری در دیتابیس راهکاران
/// </summary>
public class RahkaranStatementRowDto
{
    public string ExternalStatementId { get; set; } = string.Empty;
    public string StatementNumber { get; set; } = string.Empty;
    public string StatementType { get; set; } = "موقت";
    public DateTime StatementDate { get; set; }
    public decimal GrossCumulativeAmount { get; set; }
    public decimal CurrentPeriodGrossAmount { get; set; }
    public decimal ApprovedAmount { get; set; }
    public decimal RetentionDeductionAmount { get; set; }
    public decimal EmployerInsuranceWithheldAmount { get; set; }
    public decimal AdvanceAmortizationAmount { get; set; }
    public decimal TaxOrOtherDeductions { get; set; }
    public decimal VatAmount { get; set; }
    public decimal NetPayableAmount { get; set; }
    public string? RahkaranVoucherNumber { get; set; }
    public DateTime? RahkaranVoucherDate { get; set; }
}

/// <summary>
/// مدل نمایش صورت‌وضعیت کارکرد پیمان همراه با وضعیت مغایرت‌یابی
/// </summary>
public class ContractProgressStatementDto
{
    public int Id { get; set; }
    public int ConstructionContractId { get; set; }
    public string SourceSystem { get; set; } = "Manual";
    public string? ExternalStatementId { get; set; }
    public string StatementNumber { get; set; } = string.Empty;
    public string StatementType { get; set; } = "موقت";
    public DateTime StatementDate { get; set; }
    public decimal GrossCumulativeAmount { get; set; }
    public decimal CurrentPeriodGrossAmount { get; set; }
    public decimal ApprovedAmount { get; set; }
    public decimal RetentionDeductionAmount { get; set; }
    public decimal EmployerInsuranceWithheldAmount { get; set; }
    public decimal AdvanceAmortizationAmount { get; set; }
    public decimal TaxOrOtherDeductions { get; set; }
    public decimal VatAmount { get; set; }
    public decimal NetPayableAmount { get; set; }
    public string? RahkaranVoucherNumber { get; set; }
    public DateTime? RahkaranVoucherDate { get; set; }
    public bool HasDiscrepancy { get; set; }
    public string? DiscrepancyNotes { get; set; }
    public DateTime? LastSyncedAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>
/// ورودی ایجاد دستی صورت‌وضعیت
/// </summary>
public class CreateProgressStatementDto
{
    public int ConstructionContractId { get; set; }
    public string StatementNumber { get; set; } = string.Empty;
    public string StatementType { get; set; } = "موقت";
    public DateTime StatementDate { get; set; } = DateTime.UtcNow;
    public string? StatementDateShamsi { get; set; }
    public decimal GrossCumulativeAmount { get; set; }
    public decimal CurrentPeriodGrossAmount { get; set; }
    public decimal ApprovedAmount { get; set; }
    public decimal RetentionDeductionAmount { get; set; }
    public decimal EmployerInsuranceWithheldAmount { get; set; }
    public decimal AdvanceAmortizationAmount { get; set; }
    public decimal TaxOrOtherDeductions { get; set; }
    public decimal VatAmount { get; set; }
    public decimal NetPayableAmount { get; set; }
    public string? RahkaranVoucherNumber { get; set; }
    public DateTime? RahkaranVoucherDate { get; set; }
    public string? RahkaranVoucherDateShamsi { get; set; }
}

/// <summary>
/// ورودی ویرایش دستی صورت‌وضعیت
/// </summary>
public class UpdateProgressStatementDto
{
    public int Id { get; set; }
    public string StatementNumber { get; set; } = string.Empty;
    public string StatementType { get; set; } = "موقت";
    public DateTime StatementDate { get; set; }
    public string? StatementDateShamsi { get; set; }
    public decimal GrossCumulativeAmount { get; set; }
    public decimal CurrentPeriodGrossAmount { get; set; }
    public decimal ApprovedAmount { get; set; }
    public decimal RetentionDeductionAmount { get; set; }
    public decimal EmployerInsuranceWithheldAmount { get; set; }
    public decimal AdvanceAmortizationAmount { get; set; }
    public decimal TaxOrOtherDeductions { get; set; }
    public decimal VatAmount { get; set; }
    public decimal NetPayableAmount { get; set; }
    public string? RahkaranVoucherNumber { get; set; }
    public DateTime? RahkaranVoucherDate { get; set; }
    public string? RahkaranVoucherDateShamsi { get; set; }
}

/// <summary>
/// تل‌متری و نتیجه همگام‌سازی صورت‌وضعیت‌های یک پیمان از راهکاران
/// </summary>
public class RahkaranSyncResultDto
{
    public bool Success { get; set; }
    public int ContractId { get; set; }
    public string? ContractNumber { get; set; }
    public int InsertedCount { get; set; }
    public int UpdatedCount { get; set; }
    public int DiscrepancyCount { get; set; }
    public int TotalProcessedCount => InsertedCount + UpdatedCount;
    public string? ErrorMessage { get; set; }
    public DateTime SyncedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// تل‌متری و خلاصه همگام‌سازی دسته‌ای کلیه قراردادهای فعال از راهکاران
/// </summary>
public class RahkaranBatchSyncResultDto
{
    public bool Success { get; set; }
    public int TotalContractsProcessed { get; set; }
    public int TotalInsertedCount { get; set; }
    public int TotalUpdatedCount { get; set; }
    public int TotalDiscrepancyCount { get; set; }
    public List<RahkaranSyncResultDto> ContractResults { get; set; } = [];
    public string? ErrorMessage { get; set; }
    public DateTime CompletedAtUtc { get; set; } = DateTime.UtcNow;
}
