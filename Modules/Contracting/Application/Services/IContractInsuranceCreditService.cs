using OfficeAutomation.Modules.Contracting.Application.DTOs;
using OfficeAutomation.Modules.Contracting.Domain.Entities;

namespace OfficeAutomation.Modules.Contracting.Application.Services;

/// <summary>
/// سرویس مدیریت اعتبار ریالی، زمانی، ارزیابی بلادرنگ سقف ۶.۶٪ بیمه، ثبت تغییرات و اضافه مصرف
/// </summary>
public interface IContractInsuranceCreditService : IContractInsuranceCreditQueryService
{
    /// <summary>
    /// ایجاد یا ویرایش ردیف لیست ماهانه بیمه با کنترل سقف ریالی و فراخوانی بلادرنگ موتور هشدارها
    /// </summary>
    Task<InsuranceEntryOperationResultDto> AddOrUpdateInsuranceEntryAsync(
        SaveInsuranceEntryDto dto,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// حذف یک ردیف از دفتر کل بیمه
    /// </summary>
    Task<bool> DeleteInsuranceEntryAsync(int entryId, CancellationToken cancellationToken = default);
}
