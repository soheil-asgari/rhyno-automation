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
/// نمایش تخت (Flat) ردیف لیست ماهانه بیمه — بدون هیچ‌گونه Navigation Property
/// تا سریال‌سازی JSON هرگز با خطای Object Cycle مواجه نشود.
/// </summary>
public class InsuranceEntryDto
{
    public int Id { get; set; }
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
    public InsuranceEntryStatus Status { get; set; }
    public string StatusLabel { get; set; } = string.Empty;
    public bool IsOverrunAcknowledged { get; set; }
    public decimal OverrunAmountAtEntry { get; set; }
    public bool ExceedsCreditWarning { get; set; }
    public string? ReceiptFilePath { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    /// <summary>نگاشت امن از موجودیت EF به DTO تخت.</summary>
    public static InsuranceEntryDto FromEntity(ContractInsuranceEntry entry, bool exceedsCreditWarning = false)
    {
        ArgumentNullException.ThrowIfNull(entry);

        return new InsuranceEntryDto
        {
            Id = entry.Id,
            ConstructionContractId = entry.ConstructionContractId,
            JalaliYear = entry.JalaliYear,
            JalaliMonth = entry.JalaliMonth,
            PeriodLabel = entry.PeriodLabel,
            ListReceiptNumber = entry.ListReceiptNumber,
            InsuredPersonnelCount = entry.InsuredPersonnelCount,
            TotalInsurableWages = entry.TotalInsurableWages,
            DeclaredInsuranceAmount = entry.DeclaredInsuranceAmount,
            PaidDate = entry.PaidDate,
            Status = entry.Status,
            StatusLabel = entry.Status.ToPersianLabel(),
            IsOverrunAcknowledged = entry.IsOverrunAcknowledged,
            OverrunAmountAtEntry = entry.OverrunAmountAtEntry,
            ExceedsCreditWarning = exceedsCreditWarning || entry.OverrunAmountAtEntry > 0m,
            ReceiptFilePath = entry.ReceiptFilePath,
            Notes = entry.Notes,
            CreatedAtUtc = entry.CreatedAtUtc
        };
    }
}

/// <summary>
/// نتیجه عملیات ثبت ردیف بیمه ماهانه همراه با اعتبارسنجی سقف ریالی
/// </summary>
public class InsuranceEntryOperationResultDto
{
    public bool Success { get; set; }
    public string? Message { get; set; }
    public InsuranceEntryDto? Entry { get; set; }
    public InsuranceEntryValidationResultDto? ValidationResult { get; set; }
    public bool RequiresAcknowledgment { get; set; }
}
