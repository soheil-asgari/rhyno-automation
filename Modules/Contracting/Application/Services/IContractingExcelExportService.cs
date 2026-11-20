namespace OfficeAutomation.Modules.Contracting.Application.Services;

/// <summary>
/// سرویس تولید گزارش‌های خروجی اکسل پیشرفته (ClosedXML) برای کاردکس اعتبارات بیمه و قراردادها
/// </summary>
public interface IContractingExcelExportService
{
    /// <summary>
    /// تولید فایل اکسل چندبرگه شامل خلاصه مالی پیمان، کاردکس لیست‌های بیمه و صورت‌وضعیت‌های راهکاران
    /// </summary>
    Task<byte[]> ExportInsuranceCardexAsync(int contractId, CancellationToken ct = default);
}
