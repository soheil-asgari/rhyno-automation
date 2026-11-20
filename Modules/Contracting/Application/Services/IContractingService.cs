using OfficeAutomation.Modules.Contracting.Application.DTOs;
using OfficeAutomation.Modules.Contracting.Domain.Entities;

namespace OfficeAutomation.Modules.Contracting.Application.Services;

/// <summary>
/// سرویس جامع مدیریت قراردادهای پیمانکاری، بندها، الحاقیه‌ها، تضامین و داشبورد پایش
/// </summary>
public interface IContractingService
{
    // ── ۱. قراردادهای ساختمانی ──────────────────────────────────────────────
    Task<List<ContractListItemDto>> GetContractsAsync(ContractFilterDto? filter = null, CancellationToken cancellationToken = default);
    Task<ContractDetailDto?> GetContractByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<ConstructionContract> CreateContractAsync(CreateContractDto dto, CancellationToken cancellationToken = default);
    Task<ConstructionContract> UpdateContractAsync(UpdateContractDto dto, CancellationToken cancellationToken = default);
    Task<bool> DeleteContractAsync(int id, CancellationToken cancellationToken = default);

    // ── ۲. مواد و شرایط پیمان (شامل ورود دسته‌ای نشریه ۴۳۱۱) ───────────────────
    Task<List<ContractClauseDto>> GetClausesAsync(int contractId, CancellationToken cancellationToken = default);
    Task<ConstructionContractClause> AddClauseAsync(CreateClauseDto dto, CancellationToken cancellationToken = default);
    Task<ConstructionContractClause> UpdateClauseAsync(UpdateClauseDto dto, CancellationToken cancellationToken = default);
    Task<bool> DeleteClauseAsync(int clauseId, CancellationToken cancellationToken = default);
    Task<int> BulkImportStandardGeneralConditionsAsync(int contractId, CancellationToken cancellationToken = default);

    // ── ۳. الحاقیه‌ها و اصلاحیه‌های زمانی و مالی ────────────────────────────
    Task<List<ContractAmendmentDto>> GetAmendmentsAsync(int contractId, CancellationToken cancellationToken = default);
    Task<ConstructionContractAmendment> AddAmendmentAsync(CreateAmendmentDto dto, CancellationToken cancellationToken = default);
    Task<ConstructionContractAmendment> UpdateAmendmentAsync(UpdateAmendmentDto dto, CancellationToken cancellationToken = default);
    Task<bool> DeleteAmendmentAsync(int amendmentId, CancellationToken cancellationToken = default);

    // ── ۴. ضمانت‌نامه‌ها و وثایق بانکی ──────────────────────────────────────
    Task<List<ContractGuaranteeDto>> GetGuaranteesAsync(int contractId, CancellationToken cancellationToken = default);
    Task<ContractGuaranteeItem> AddGuaranteeAsync(CreateGuaranteeDto dto, CancellationToken cancellationToken = default);
    Task<ContractGuaranteeItem> UpdateGuaranteeAsync(UpdateGuaranteeDto dto, CancellationToken cancellationToken = default);
    Task<bool> DeleteGuaranteeAsync(int guaranteeId, CancellationToken cancellationToken = default);

    // ── ۵. صورت‌وضعیت‌های کارکرد و تعدیل (ثبت دستی و مرور) ───────────────────
    Task<List<ContractProgressStatementDto>> GetProgressStatementsAsync(int contractId, CancellationToken cancellationToken = default);
    Task<ContractProgressStatement> CreateManualProgressStatementAsync(CreateProgressStatementDto dto, CancellationToken cancellationToken = default);
    Task<ContractProgressStatement> UpdateProgressStatementAsync(UpdateProgressStatementDto dto, CancellationToken cancellationToken = default);
    Task<bool> DeleteProgressStatementAsync(int statementId, CancellationToken cancellationToken = default);

    // ── ۶. اشتراک‌های هشدار هوشمند و تاریخچه لاگ‌ها ───────────────────────────
    Task<List<ContractAlertSubscriptionDto>> GetAlertSubscriptionsAsync(int contractId, CancellationToken cancellationToken = default);
    Task<ContractAlertSubscription> AddAlertSubscriptionAsync(CreateAlertSubscriptionDto dto, CancellationToken cancellationToken = default);
    Task<ContractAlertSubscription> UpdateAlertSubscriptionAsync(UpdateAlertSubscriptionDto dto, CancellationToken cancellationToken = default);
    Task<bool> DeleteAlertSubscriptionAsync(int subscriptionId, CancellationToken cancellationToken = default);
    Task<List<ContractAlertLogDto>> GetAlertLogsAsync(int contractId, CancellationToken cancellationToken = default);
    Task<ContractAlertEvaluationResultDto> TriggerContractAlertEvaluationAsync(int contractId, bool forceResend = false, CancellationToken cancellationToken = default);

    // ── ۷. آمار داشبورد و دیده‌بان پروژه‌های در معرض ریسک ────────────────────
    Task<ContractingDashboardSummaryDto> GetDashboardSummaryAsync(CancellationToken cancellationToken = default);
}
