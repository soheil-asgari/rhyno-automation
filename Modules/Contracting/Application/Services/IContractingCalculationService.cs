using OfficeAutomation.Modules.Contracting.Application.DTOs;
using OfficeAutomation.Modules.Contracting.Domain.Entities;

namespace OfficeAutomation.Modules.Contracting.Application.Services;

/// <summary>
/// موتور محاسبات قطعی مالیات، سقف بیمه ماده ۳۸ و تعدیلات ریالی/زمانی قراردادهای پیمانکاری
/// </summary>
public interface IContractingCalculationService
{
    /// <summary>
    /// محاسبه دقیق ریاضی و سمت سرور کلیه مبالغ و کسورات قانونی با گردکرد AwayFromZero
    /// </summary>
    /// <param name="effectiveAmount">مبلغ موثر پیمان</param>
    /// <param name="contractorInsRate">درصد سهم بیمه پیمانکار (پیش‌فرض ۱.۶٪)</param>
    /// <param name="employerInsRate">درصد سهم بیمه کارفرما (پیش‌فرض ۵.۰٪)</param>
    /// <param name="retentionRate">درصد سپرده حسن انجام کار (پیش‌فرض ۱۰.۰٪)</param>
    /// <param name="vatRate">درصد مالیات بر ارزش افزوده (پیش‌فرض ۱۰.۰٪)</param>
    /// <returns>نتایج محاسبات مالی و سقف بیمه</returns>
    ContractCalculationResultDto CalculateFinancials(
        decimal effectiveAmount,
        decimal contractorInsRate,
        decimal employerInsRate,
        decimal retentionRate,
        decimal vatRate);

    /// <summary>
    /// اعمال محاسبات مالی و به‌روزرسانی فیلدهای کش‌شده روی موجودیت پیمان
    /// </summary>
    void ApplyFinancialsToContract(ConstructionContract contract);

    /// <summary>
    /// بازنگری و محاسبه مجدد الحاقیه‌ها، مبالغ موثر، تاریخ پایان و فیلدهای کش‌شده در پایگاه داده
    /// </summary>
    Task RecalculateContractFinancialsAsync(int contractId, CancellationToken cancellationToken = default);
}
