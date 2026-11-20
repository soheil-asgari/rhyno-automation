namespace OfficeAutomation.Modules.Contracting.Infrastructure.Sms;

/// <summary>
/// ارائه‌دهنده سرویس ارسال پیامک ماژول پیمانکاری ساختمانی
/// </summary>
public interface IContractingSmsSender
{
    /// <summary>
    /// ارسال پیامک به شماره موبایل با اعتبارسنجی و تبدیل به فرمت استاندارد ایرانی
    /// </summary>
    Task<SmsSendResult> SendAsync(string mobileNumber, string message, CancellationToken ct = default);

    /// <summary>
    /// نرمال‌سازی و تبدیل شماره موبایل ایرانی به قالب استاندارد 09xxxxxxxxx
    /// </summary>
    string? NormalizeMobileNumber(string? mobileNumber);
}
