using OfficeAutomation.Modules.Contracting.Application.DTOs;
using OfficeAutomation.Modules.Contracting.Domain.Entities;

namespace OfficeAutomation.Modules.Contracting.Application.Services;

/// <summary>
/// سرویس کوئری و دریافت اطلاعات اعتبارات بیمه و مواعد زمانی پیمان (فاقد هرگونه وابستگی به موتور هشدارها)
/// </summary>
public interface IContractInsuranceCreditQueryService
{
    /// <summary>
    /// دریافت خلاصه جامع اعتبار ریالی و زمانی بیمه و تحلیل نرخ سوخت (Burn-Rate)
    /// </summary>
    Task<ContractInsuranceCreditSummaryDto> GetCreditSummaryAsync(
        int contractId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// پیش‌نمایش بلادرنگ (AJAX) تاثیر ثبت یا ویرایش یک ردیف بیمه بر سقف ۶.۶٪ قبل از ذخیره
    /// </summary>
    Task<InsuranceEntryValidationResultDto> PreviewInsuranceEntryAsync(
        int contractId,
        decimal proposedAmount,
        int? excludeEntryId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// دریافت فهرست کلیه ردیف‌های بیمه ثبت‌شده برای یک قرارداد
    /// </summary>
    Task<List<ContractInsuranceEntry>> GetInsuranceEntriesAsync(
        int contractId,
        CancellationToken cancellationToken = default);
}
