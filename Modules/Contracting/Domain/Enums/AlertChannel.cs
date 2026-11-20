namespace OfficeAutomation.Modules.Contracting.Domain.Enums;

/// <summary>
/// کانال ارسال هشدارها و اعلان‌های پیمانکاری
/// </summary>
public enum AlertChannel
{
    /// <summary>درون‌برنامه‌ای (In-App Notification)</summary>
    InApp = 1,

    /// <summary>پیامک (SMS)</summary>
    Sms = 2,

    /// <summary>هر دو کانال درون‌برنامه‌ای و پیامک</summary>
    Both = 3
}
