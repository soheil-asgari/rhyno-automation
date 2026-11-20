using OfficeAutomation.Modules.Contracting.Application.DTOs;

namespace OfficeAutomation.Modules.Contracting.Infrastructure.Rahkaran;

/// <summary>
/// کلاینت ارتباط مستقیم و خواندنی با پایگاه داده SQL Server سامانه راهکاران
/// </summary>
public interface IRahkaranClient
{
    /// <summary>
    /// واکشی صورت‌وضعیت‌های کارکرد از راهکاران بر مبنای کد تفصیلی یا شماره پیمان
    /// </summary>
    Task<List<RahkaranStatementRowDto>> FetchStatementsAsync(
        string? dlCode,
        string? contractCode,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// تست اتصال و اجرای آزمایشی کوئری استخراج صورت‌وضعیت‌ها از راهکاران
    /// </summary>
    Task<(bool Success, string Message, int SampleCount)> TestConnectionAsync(
        string? connectionStringOverride,
        string? queryTemplateOverride,
        CancellationToken cancellationToken = default);
}
