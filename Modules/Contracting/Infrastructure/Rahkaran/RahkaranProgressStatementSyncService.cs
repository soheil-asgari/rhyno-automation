using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OfficeAutomation.Modules.Contracting.Application.DTOs;
using OfficeAutomation.Modules.Contracting.Domain.Entities;
using OfficeAutomation.Modules.Contracting.Domain.Enums;
using OfficeAutomation.Modules.Contracting.Infrastructure.Persistence;

namespace OfficeAutomation.Modules.Contracting.Infrastructure.Rahkaran;

/// <summary>
/// پیاده‌سازی سرویس همگام‌سازی و مغایرت‌یابی صورت‌وضعیت‌های راهکاران
/// </summary>
public class RahkaranProgressStatementSyncService : IRahkaranProgressStatementSyncService
{
    private readonly ContractingDbContext _context;
    private readonly IRahkaranClient _rahkaranClient;
    private readonly IOptionsMonitor<RahkaranOptions> _options;
    private readonly ILogger<RahkaranProgressStatementSyncService> _logger;

    public RahkaranProgressStatementSyncService(
        ContractingDbContext context,
        IRahkaranClient rahkaranClient,
        IOptionsMonitor<RahkaranOptions> options,
        ILogger<RahkaranProgressStatementSyncService> logger)
    {
        _context = context;
        _rahkaranClient = rahkaranClient;
        _options = options;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<RahkaranSyncResultDto> SyncContractStatementsAsync(
        int contractId,
        CancellationToken cancellationToken = default)
    {
        var contract = await _context.ConstructionContracts
            .Include(c => c.ProgressStatements)
            .FirstOrDefaultAsync(c => c.Id == contractId && !c.IsDeleted, cancellationToken);

        if (contract == null)
        {
            return new RahkaranSyncResultDto
            {
                Success = false,
                ContractId = contractId,
                ErrorMessage = $"قرارداد با شناسه {contractId} یافت نشد."
            };
        }

        if (string.IsNullOrWhiteSpace(contract.RahkaranDetailCode) && string.IsNullOrWhiteSpace(contract.RahkaranContractCode))
        {
            return new RahkaranSyncResultDto
            {
                Success = false,
                ContractId = contractId,
                ContractNumber = contract.ContractNumber,
                ErrorMessage = "قرارداد دارای کد تفصیلی راهکاران یا کد قرارداد متناظر نیست."
            };
        }

        try
        {
            var rows = await _rahkaranClient.FetchStatementsAsync(
                contract.RahkaranDetailCode,
                contract.RahkaranContractCode,
                cancellationToken);

            int insertedCount = 0;
            int updatedCount = 0;
            int discrepancyCount = 0;
            var tolerance = _options.CurrentValue.RoundingTolerance;

            foreach (var row in rows)
            {
                var existing = contract.ProgressStatements.FirstOrDefault(s =>
                    (!string.IsNullOrWhiteSpace(s.ExternalStatementId) && s.ExternalStatementId == row.ExternalStatementId) ||
                    (s.StatementNumber == row.StatementNumber && s.SourceSystem == "Rahkaran"));

                if (existing != null)
                {
                    // به‌روزرسانی فیلدهای صورت‌وضعیت
                    existing.ExternalStatementId = row.ExternalStatementId;
                    existing.StatementNumber = row.StatementNumber;
                    existing.StatementType = row.StatementType;
                    existing.StatementDate = row.StatementDate;
                    existing.GrossCumulativeAmount = row.GrossCumulativeAmount;
                    existing.CurrentPeriodGrossAmount = row.CurrentPeriodGrossAmount;
                    existing.ApprovedAmount = row.ApprovedAmount;
                    existing.RetentionDeductionAmount = row.RetentionDeductionAmount;
                    existing.EmployerInsuranceWithheldAmount = row.EmployerInsuranceWithheldAmount;
                    existing.AdvanceAmortizationAmount = row.AdvanceAmortizationAmount;
                    existing.TaxOrOtherDeductions = row.TaxOrOtherDeductions;
                    existing.VatAmount = row.VatAmount;
                    existing.NetPayableAmount = row.NetPayableAmount;
                    existing.RahkaranVoucherNumber = row.RahkaranVoucherNumber;
                    existing.RahkaranVoucherDate = row.RahkaranVoucherDate;
                    existing.SourceSystem = "Rahkaran";
                    existing.LastSyncedAtUtc = DateTime.UtcNow;

                    ReconcileStatement(existing, contract, tolerance);
                    updatedCount++;

                    if (existing.HasDiscrepancy)
                    {
                        discrepancyCount++;
                    }
                }
                else
                {
                    // درج ردیف جدید
                    var newStatement = new ContractProgressStatement
                    {
                        ConstructionContractId = contract.Id,
                        SourceSystem = "Rahkaran",
                        ExternalStatementId = row.ExternalStatementId,
                        StatementNumber = row.StatementNumber,
                        StatementType = row.StatementType,
                        StatementDate = row.StatementDate,
                        GrossCumulativeAmount = row.GrossCumulativeAmount,
                        CurrentPeriodGrossAmount = row.CurrentPeriodGrossAmount,
                        ApprovedAmount = row.ApprovedAmount,
                        RetentionDeductionAmount = row.RetentionDeductionAmount,
                        EmployerInsuranceWithheldAmount = row.EmployerInsuranceWithheldAmount,
                        AdvanceAmortizationAmount = row.AdvanceAmortizationAmount,
                        TaxOrOtherDeductions = row.TaxOrOtherDeductions,
                        VatAmount = row.VatAmount,
                        NetPayableAmount = row.NetPayableAmount,
                        RahkaranVoucherNumber = row.RahkaranVoucherNumber,
                        RahkaranVoucherDate = row.RahkaranVoucherDate,
                        LastSyncedAtUtc = DateTime.UtcNow,
                        CreatedAtUtc = DateTime.UtcNow
                    };

                    ReconcileStatement(newStatement, contract, tolerance);
                    await _context.ContractProgressStatements.AddAsync(newStatement, cancellationToken);
                    insertedCount++;

                    if (newStatement.HasDiscrepancy)
                    {
                        discrepancyCount++;
                    }
                }
            }

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Rahkaran progress statements synced for contract {ContractNumber}: Inserted={Inserted}, Updated={Updated}, Discrepancies={Discrepancies}",
                contract.ContractNumber, insertedCount, updatedCount, discrepancyCount);

            return new RahkaranSyncResultDto
            {
                Success = true,
                ContractId = contract.Id,
                ContractNumber = contract.ContractNumber,
                InsertedCount = insertedCount,
                UpdatedCount = updatedCount,
                DiscrepancyCount = discrepancyCount,
                SyncedAtUtc = DateTime.UtcNow
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to sync Rahkaran progress statements for contract {ContractNumber}", contract.ContractNumber);
            return new RahkaranSyncResultDto
            {
                Success = false,
                ContractId = contract.Id,
                ContractNumber = contract.ContractNumber,
                ErrorMessage = $"خطا در برقراری ارتباط با پایگاه داده راهکاران: {ex.Message}"
            };
        }
    }

    /// <inheritdoc />
    public async Task<RahkaranBatchSyncResultDto> SyncAllActiveContractsAsync(CancellationToken cancellationToken = default)
    {
        var activeContracts = await _context.ConstructionContracts
            .AsNoTracking()
            .Where(c => !c.IsDeleted &&
                        c.Status != ContractingProjectStatus.Closed &&
                        c.Status != ContractingProjectStatus.Terminated &&
                        (!string.IsNullOrWhiteSpace(c.RahkaranDetailCode) || !string.IsNullOrWhiteSpace(c.RahkaranContractCode)))
            .Select(c => c.Id)
            .ToListAsync(cancellationToken);

        var batchResult = new RahkaranBatchSyncResultDto
        {
            TotalContractsProcessed = activeContracts.Count
        };

        foreach (var contractId in activeContracts)
        {
            var singleResult = await SyncContractStatementsAsync(contractId, cancellationToken);
            batchResult.ContractResults.Add(singleResult);
            if (singleResult.Success)
            {
                batchResult.TotalInsertedCount += singleResult.InsertedCount;
                batchResult.TotalUpdatedCount += singleResult.UpdatedCount;
                batchResult.TotalDiscrepancyCount += singleResult.DiscrepancyCount;
            }
        }

        batchResult.Success = batchResult.ContractResults.All(r => r.Success);
        batchResult.CompletedAtUtc = DateTime.UtcNow;

        return batchResult;
    }

    /// <inheritdoc />
    public void ReconcileStatement(
        ContractProgressStatement statement,
        ConstructionContract contract,
        decimal? tolerance = null)
    {
        var tol = tolerance ?? _options.CurrentValue.RoundingTolerance;
        var discrepancies = new List<string>();

        // ۱. سپرده حسن انجام کار (معمولاً ۱۰٪ مبلغ تاییدشده)
        var expectedRetention = Math.Round(
            statement.ApprovedAmount * (contract.GoodPerformanceRetentionRate / 100m),
            2,
            MidpointRounding.AwayFromZero);
        var retentionDiff = Math.Abs(statement.RetentionDeductionAmount - expectedRetention);

        if (retentionDiff > tol)
        {
            discrepancies.Add($"مغایرت در کسر سپرده حسن انجام کار: انتظار={expectedRetention:N0} ریال، ثبت‌شده={statement.RetentionDeductionAmount:N0} ریال، اختلاف={retentionDiff:N0} ریال");
        }

        // ۲. مالیات بر ارزش افزوده (معمولاً ۱۰٪ مبلغ تاییدشده)
        var expectedVat = Math.Round(
            statement.ApprovedAmount * (contract.VatRate / 100m),
            2,
            MidpointRounding.AwayFromZero);
        var vatDiff = Math.Abs(statement.VatAmount - expectedVat);

        if (vatDiff > tol)
        {
            discrepancies.Add($"مغایرت در ارزش افزوده: انتظار={expectedVat:N0} ریال، ثبت‌شده={statement.VatAmount:N0} ریال، اختلاف={vatDiff:N0} ریال");
        }

        // ۳. کسر سهم سپرده بیمه نزد کارفرما (معمولاً ۵٪ ماده ۳۸)
        var expectedInsuranceWithholding = Math.Round(
            statement.ApprovedAmount * (contract.EmployerInsuranceRate / 100m),
            2,
            MidpointRounding.AwayFromZero);
        var insuranceDiff = Math.Abs(statement.EmployerInsuranceWithheldAmount - expectedInsuranceWithholding);

        if (insuranceDiff > tol)
        {
            discrepancies.Add($"مغایرت در سپرده بیمه نزد کارفرما (ماده ۳۸): انتظار={expectedInsuranceWithholding:N0} ریال، ثبت‌شده={statement.EmployerInsuranceWithheldAmount:N0} ریال، اختلاف={insuranceDiff:N0} ریال");
        }

        statement.HasDiscrepancy = discrepancies.Count > 0;
        statement.DiscrepancyNotes = statement.HasDiscrepancy
            ? string.Join(" | ", discrepancies)
            : null;
    }
}
