using OfficeAutomation.Modules.Contracting.Domain.Entities;
using OfficeAutomation.Modules.Contracting.Domain.Enums;

namespace OfficeAutomation.Modules.Contracting.Application.DTOs;

/// <summary>
/// ورودی ایجاد یا ویرایش ردیف دفتر کل بیمه ماهانه
/// </summary>
public class SaveInsuranceEntryDto
{
    public int? Id { get; set; }
    public int ConstructionContractId { get; set; }
    public int JalaliYear { get; set; }
    public int JalaliMonth { get; set; }
    public string PeriodLabel { get; set; } = string.Empty;
    public string? ListReceiptNumber { get; set; }
    public int InsuredPersonnelCount { get; set; }
    public decimal TotalInsurableWages { get; set; }
    public decimal DeclaredInsuranceAmount { get; set; }
    public DateTime? PaidDate { get; set; }
    public string? PaidDateShamsi { get; set; }
    public InsuranceEntryStatus Status { get; set; } = InsuranceEntryStatus.Draft;
    public bool IsOverrunAcknowledged { get; set; }
    public string? ReceiptFilePath { get; set; }
    public string? Notes { get; set; }
    public string? CurrentUserId { get; set; }
}

/// <summary>
/// نتیجه عملیات ثبت ردیف بیمه ماهانه همراه با اعتبارسنجی سقف ریالی
/// </summary>
public class InsuranceEntryOperationResultDto
{
    public bool Success { get; set; }
    public string? Message { get; set; }
    public ContractInsuranceEntry? Entry { get; set; }
    public InsuranceEntryValidationResultDto? ValidationResult { get; set; }
    public bool RequiresAcknowledgment { get; set; }
}
