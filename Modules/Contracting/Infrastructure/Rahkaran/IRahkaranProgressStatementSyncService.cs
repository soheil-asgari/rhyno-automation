using OfficeAutomation.Modules.Contracting.Application.DTOs;
using OfficeAutomation.Modules.Contracting.Domain.Entities;

namespace OfficeAutomation.Modules.Contracting.Infrastructure.Rahkaran;

/// <summary>
/// سرویس یکپارچه‌سازی و همگام‌سازی صورت‌وضعیت‌های کارکرد از راهکاران و مغایرت‌یابی کسور قانونی
/// </summary>
public interface IRahkaranProgressStatementSyncService
{
    /// <summary>
    /// همگام‌سازی و درج/به‌روزرسانی نامیرای (idempotent upsert) صورت‌وضعیت‌های یک قرارداد از راهکاران
    /// </summary>
    Task<RahkaranSyncResultDto> SyncContractStatementsAsync(int contractId, CancellationToken cancellationToken = default);

    /// <summary>
    /// همگام‌سازی دسته‌ای کلیه قراردادهای فعال دارای کد تفصیلی یا کد قرارداد راهکاران
    /// </summary>
    Task<RahkaranBatchSyncResultDto> SyncAllActiveContractsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// مغایرت‌یابی و تطبیق خودکار کسورات صورت‌وضعیت (سپرده حسن انجام کار، ارزش افزوده، سپرده بیمه) با قوانین پیمان
    /// </summary>
    void ReconcileStatement(ContractProgressStatement statement, ConstructionContract contract, decimal? tolerance = null);
}
