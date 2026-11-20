using OfficeAutomation.Modules.Contracting.Application.DTOs;

namespace OfficeAutomation.Modules.Contracting.Application.Services;

/// <summary>
/// موتور ارزیابی بلادرنگ و چندکاناله (پیامک + درون‌برنامه‌ای) اعتبارات بیمه و مهلت پیمان با مکانیزم یکتاسازی (Deduplication)
/// </summary>
public interface IContractingAlertEvaluatorService
{
    /// <summary>
    /// ارزیابی کلیه هشدارهای ریالی و زمانی قرارداد و ارسال اعلان‌ها از طریق کانال‌های مشخص‌شده
    /// </summary>
    /// <param name="contractId">شناسه قرارداد</param>
    /// <param name="forceResend">در صورت true، بررسی سوابق قبلی نادیده گرفته شده و پیام‌ها مجدداً ارسال می‌شوند (دکمه تست/ارسال مجدد)</param>
    /// <param name="cancellationToken">توکن لغو عملیات</param>
    Task<ContractAlertEvaluationResultDto> EvaluateContractAlertsAsync(
        int contractId,
        bool forceResend = false,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// ارزیابی کلیه قراردادهای فعال در قالب جاب روزانه
    /// </summary>
    Task<List<ContractAlertEvaluationResultDto>> EvaluateAllActiveContractsAsync(CancellationToken cancellationToken = default);
}
