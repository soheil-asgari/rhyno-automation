namespace OfficeAutomation.Modules.Contracting.Infrastructure.Sms;

/// <summary>
/// نتیجه ارسال پیامک از طریق ارائه‌دهنده پیامک
/// </summary>
public class SmsSendResult
{
    public bool IsSuccess { get; set; }
    public string? MessageId { get; set; }
    public string? Provider { get; set; }
    public string? ResponseRaw { get; set; }
    public string? ErrorMessage { get; set; }

    public static SmsSendResult Success(string provider, string? messageId = null, string? responseRaw = null)
    {
        return new SmsSendResult
        {
            IsSuccess = true,
            Provider = provider,
            MessageId = messageId,
            ResponseRaw = responseRaw
        };
    }

    public static SmsSendResult Failed(string provider, string errorMessage, string? responseRaw = null)
    {
        return new SmsSendResult
        {
            IsSuccess = false,
            Provider = provider,
            ErrorMessage = errorMessage,
            ResponseRaw = responseRaw
        };
    }
}
