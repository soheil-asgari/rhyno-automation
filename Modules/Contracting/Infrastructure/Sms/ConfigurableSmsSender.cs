using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace OfficeAutomation.Modules.Contracting.Infrastructure.Sms;

/// <summary>
/// پیاده‌سازی ارائه‌دهنده پیامک با قابلیت اتصال به درگاه‌های ایرانی (کاوه‌نگار، SMS.ir، فراز، وب‌هوک و شبیه‌ساز)
/// </summary>
public class ConfigurableSmsSender : IContractingSmsSender
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IOptionsMonitor<ContractingSmsOptions> _options;
    private readonly ILogger<ConfigurableSmsSender> _logger;

    public ConfigurableSmsSender(
        IHttpClientFactory _httpClientFactory,
        IOptionsMonitor<ContractingSmsOptions> options,
        ILogger<ConfigurableSmsSender> logger)
    {
        this._httpClientFactory = _httpClientFactory;
        _options = options;
        _logger = logger;
    }

    /// <inheritdoc />
    public string? NormalizeMobileNumber(string? mobileNumber)
    {
        if (string.IsNullOrWhiteSpace(mobileNumber))
        {
            return null;
        }

        // حذف فاصله‌ها، خط تیره‌ها و پرانتزها
        var cleaned = Regex.Replace(mobileNumber.Trim(), @"[\s\-\(\)\+]", "");

        // تبدیل +98 یا 0098 یا 98 به 0
        if (cleaned.StartsWith("0098") && cleaned.Length == 14)
        {
            cleaned = "0" + cleaned[4..];
        }
        else if (cleaned.StartsWith("98") && cleaned.Length == 12)
        {
            cleaned = "0" + cleaned[2..];
        }
        else if (cleaned.StartsWith("9") && cleaned.Length == 10)
        {
            cleaned = "0" + cleaned;
        }

        // بررسی انطباق با الگوی شماره همراه معتبر ایران: 09xxxxxxxxx
        if (Regex.IsMatch(cleaned, @"^09\d{9}$"))
        {
            return cleaned;
        }

        return null;
    }

    /// <inheritdoc />
    public async Task<SmsSendResult> SendAsync(string mobileNumber, string message, CancellationToken ct = default)
    {
        var normalizedNumber = NormalizeMobileNumber(mobileNumber);
        if (string.IsNullOrWhiteSpace(normalizedNumber))
        {
            return SmsSendResult.Failed("Validator", $"شماره موبایل وارد شده ({mobileNumber}) معتبر نمی‌باشد.");
        }

        var opt = _options.CurrentValue;
        if (!opt.Enabled)
        {
            _logger.LogInformation("SMS sending is disabled in configuration. Skipping message to {Mobile}", normalizedNumber);
            return SmsSendResult.Success("Disabled", "SKIPPED_DISABLED", "ارسال پیامک در تنظیمات غیرفعال است.");
        }

        var provider = opt.Provider?.Trim() ?? "Mock";

        try
        {
            switch (provider.ToLowerInvariant())
            {
                case "kavenegar":
                    return await SendKavenegarAsync(opt, normalizedNumber, message, ct);

                case "smsir":
                    return await SendSmsIrAsync(opt, normalizedNumber, message, ct);

                case "farazsms":
                case "ippanel":
                    return await SendFarazSmsAsync(opt, normalizedNumber, message, ct);

                case "customwebhook":
                    return await SendCustomWebhookAsync(opt, normalizedNumber, message, ct);

                case "mock":
                case "logonly":
                default:
                    return SendMockSms(normalizedNumber, message);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send SMS to {Mobile} via {Provider}", normalizedNumber, provider);
            return SmsSendResult.Failed(provider, $"خطا در ارسال پیامک: {ex.Message}");
        }
    }

    private SmsSendResult SendMockSms(string mobile, string message)
    {
        var fakeId = $"MOCK-{Guid.NewGuid():N}"[..16];
        _logger.LogInformation(
            "[MOCK SMS SENT] To: {Mobile} | ID: {MessageId} | Message:\n{Message}",
            mobile, fakeId, message);

        return SmsSendResult.Success("Mock", fakeId, "پیامک در محیط توسعه شبیه‌سازی و در لاگ سیستم ثبت گردید.");
    }

    private async Task<SmsSendResult> SendKavenegarAsync(ContractingSmsOptions opt, string mobile, string message, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(opt.ApiKey))
        {
            return SmsSendResult.Failed("Kavenegar", "کلید API کاوه‌نگار تنظیم نشده است.");
        }

        var client = _httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(Math.Max(5, opt.TimeoutSeconds));

        var url = $"https://api.kavenegar.com/v1/{opt.ApiKey}/sms/send.json";
        var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            { "receptor", mobile },
            { "message", message },
            { "sender", opt.LineNumber ?? string.Empty }
        });

        var response = await client.PostAsync(url, content, ct);
        var raw = await response.Content.ReadAsStringAsync(ct);

        if (response.IsSuccessStatusCode)
        {
            return SmsSendResult.Success("Kavenegar", null, raw);
        }

        return SmsSendResult.Failed("Kavenegar", $"پاسخ ناموفق کاوه‌نگار: {response.StatusCode}", raw);
    }

    private async Task<SmsSendResult> SendSmsIrAsync(ContractingSmsOptions opt, string mobile, string message, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(opt.ApiKey))
        {
            return SmsSendResult.Failed("SmsIr", "کلید API سامانه SMS.ir تنظیم نشده است.");
        }

        var client = _httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(Math.Max(5, opt.TimeoutSeconds));
        client.DefaultRequestHeaders.Add("x-api-key", opt.ApiKey);

        var payload = new
        {
            lineNumber = opt.LineNumber ?? "3000",
            messageText = message,
            mobiles = new[] { mobile }
        };

        var response = await client.PostAsJsonAsync("https://api.sms.ir/v1/send/bulk", payload, ct);
        var raw = await response.Content.ReadAsStringAsync(ct);

        if (response.IsSuccessStatusCode)
        {
            return SmsSendResult.Success("SmsIr", null, raw);
        }

        return SmsSendResult.Failed("SmsIr", $"خطای سرویس SMS.ir: {response.StatusCode}", raw);
    }

    private async Task<SmsSendResult> SendFarazSmsAsync(ContractingSmsOptions opt, string mobile, string message, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(opt.ApiKey))
        {
            return SmsSendResult.Failed("FarazSms", "کلید API فراز اس‌ام‌اس تنظیم نشده است.");
        }

        var client = _httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(Math.Max(5, opt.TimeoutSeconds));

        var payload = new
        {
            op = "send",
            uname = opt.ApiKey,
            from = opt.LineNumber ?? "3000",
            to = new[] { mobile },
            msg = message
        };

        var response = await client.PostAsJsonAsync("https://ippanel.com/services.jspd", payload, ct);
        var raw = await response.Content.ReadAsStringAsync(ct);

        if (response.IsSuccessStatusCode)
        {
            return SmsSendResult.Success("FarazSms", null, raw);
        }

        return SmsSendResult.Failed("FarazSms", $"خطای فراز اس‌ام‌اس: {response.StatusCode}", raw);
    }

    private async Task<SmsSendResult> SendCustomWebhookAsync(ContractingSmsOptions opt, string mobile, string message, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(opt.EndpointUrl))
        {
            return SmsSendResult.Failed("CustomWebhook", "آدرس EndpointUrl وب‌هوک تنظیم نشده است.");
        }

        var client = _httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(Math.Max(5, opt.TimeoutSeconds));

        var payload = new
        {
            mobileNumber = mobile,
            messageBody = message,
            timestampUtc = DateTime.UtcNow
        };

        var response = await client.PostAsJsonAsync(opt.EndpointUrl, payload, ct);
        var raw = await response.Content.ReadAsStringAsync(ct);

        if (response.IsSuccessStatusCode)
        {
            return SmsSendResult.Success("CustomWebhook", null, raw);
        }

        return SmsSendResult.Failed("CustomWebhook", $"خطای وب‌هوک اختصاصی: {response.StatusCode}", raw);
    }
}
