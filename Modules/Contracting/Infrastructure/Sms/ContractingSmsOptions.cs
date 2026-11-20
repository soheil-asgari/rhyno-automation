namespace OfficeAutomation.Modules.Contracting.Infrastructure.Sms;

/// <summary>
/// تنظیمات درگاه پیامک ماژول پیمانکاری (پشتیبانی از کاوه‌نگار، SMS.ir، فراز اس‌ام‌اس، وب‌هوک اختصاصی و حالت شبیه‌ساز)
/// </summary>
public class ContractingSmsOptions
{
    public const string SectionName = "Contracting:Sms";

    /// <summary>نام ارائه‌دهنده پیامک: Mock, Kavenegar, SmsIr, FarazSms, CustomWebhook</summary>
    public string Provider { get; set; } = "Mock";

    /// <summary>کلید دسترسی یا API Key سرویس پیامک</summary>
    public string? ApiKey { get; set; }

    /// <summary>شماره خط ارسال‌کننده پیامک (مثلاً 1000... یا 3000...)</summary>
    public string? LineNumber { get; set; }

    /// <summary>آدرس Endpoint اختصاصی یا وب‌هوک (در صورت استفاده از CustomWebhook)</summary>
    public string? EndpointUrl { get; set; }

    /// <summary>آیا ارسال پیامک فعال است؟</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>مهلت زمانی درخواست HTTP به ثانیه (پیش‌فرض ۱۰ ثانیه)</summary>
    public int TimeoutSeconds { get; set; } = 10;
}
