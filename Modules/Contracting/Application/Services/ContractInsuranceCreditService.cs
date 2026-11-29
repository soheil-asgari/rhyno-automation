using Microsoft.EntityFrameworkCore;
using OfficeAutomation.Modules.Contracting.Application.DTOs;
using OfficeAutomation.Modules.Contracting.Domain.Entities;
using OfficeAutomation.Modules.Contracting.Domain.Enums;
using OfficeAutomation.Modules.Contracting.Infrastructure.Persistence;

namespace OfficeAutomation.Modules.Contracting.Application.Services;

/// <summary>
/// پیاده‌سازی سرویس کنترل اعتبار بیمه ماده ۳۸، ثبت تغییرات و فراخوانی بلادرنگ ارزیاب هشدارها
/// متدهای کوئری و پیش‌نمایش به سرویس IContractInsuranceCreditQueryService محول (Delegate) می‌شوند.
/// </summary>
public class ContractInsuranceCreditService : IContractInsuranceCreditService
{
    private readonly ContractingDbContext _context;
    private readonly IContractInsuranceCreditQueryService _queryService;
    private readonly IContractingAlertEvaluatorService? _alertEvaluatorService;

    public ContractInsuranceCreditService(
        ContractingDbContext context,
        IContractInsuranceCreditQueryService queryService,
        IContractingAlertEvaluatorService? alertEvaluatorService = null)
    {
        _context = context;
        _queryService = queryService;
        _alertEvaluatorService = alertEvaluatorService;
    }

    /// <inheritdoc />
    public Task<ContractInsuranceCreditSummaryDto> GetCreditSummaryAsync(
        int contractId,
        CancellationToken cancellationToken = default)
    {
        return _queryService.GetCreditSummaryAsync(contractId, cancellationToken);
    }

    /// <inheritdoc />
    public Task<InsuranceEntryValidationResultDto> PreviewInsuranceEntryAsync(
        int contractId,
        decimal proposedAmount,
        int? excludeEntryId = null,
        CancellationToken cancellationToken = default)
    {
        return _queryService.PreviewInsuranceEntryAsync(contractId, proposedAmount, excludeEntryId, cancellationToken);
    }

    /// <inheritdoc />
    public Task<List<ContractInsuranceEntry>> GetInsuranceEntriesAsync(
        int contractId,
        CancellationToken cancellationToken = default)
    {
        return _queryService.GetInsuranceEntriesAsync(contractId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<InsuranceEntryOperationResultDto> AddOrUpdateInsuranceEntryAsync(
        SaveInsuranceEntryDto dto,
        CancellationToken cancellationToken = default)
    {
        var validation = await PreviewInsuranceEntryAsync(
            dto.ConstructionContractId,
            dto.DeclaredInsuranceAmount,
            dto.Id,
            cancellationToken);

        // اگر سقف نقض شده باشد و کاربر تاییدیه صریح نداده باشد، عملیات متوقف و هشدار ساختاریافته برگشت داده می‌شود
        if (validation.WillExceedCeiling && !dto.IsOverrunAcknowledged)
        {
            return new InsuranceEntryOperationResultDto
            {
                Success = false,
                RequiresAcknowledgment = true,
                Message = validation.WarningMessage,
                ValidationResult = validation
            };
        }

        ContractInsuranceEntry entry;
        if (dto.Id.HasValue && dto.Id.Value > 0)
        {
            entry = await _context.ContractInsuranceEntries
                .FirstOrDefaultAsync(e => e.Id == dto.Id.Value && e.ConstructionContractId == dto.ConstructionContractId, cancellationToken)
                ?? throw new InvalidOperationException($"ردیف بیمه با شناسه {dto.Id.Value} یافت نشد.");
        }
        else
        {
            entry = new ContractInsuranceEntry
            {
                ConstructionContractId = dto.ConstructionContractId,
                CreatedByUserId = dto.CurrentUserId,
                CreatedAtUtc = DateTime.UtcNow
            };
            await _context.ContractInsuranceEntries.AddAsync(entry, cancellationToken);
        }

        entry.JalaliYear = dto.JalaliYear;
        entry.JalaliMonth = dto.JalaliMonth;
        entry.PeriodLabel = !string.IsNullOrWhiteSpace(dto.PeriodLabel)
            ? dto.PeriodLabel
            : $"{dto.JalaliYear}/{dto.JalaliMonth:D2}";
        entry.ListReceiptNumber = dto.ListReceiptNumber;
        entry.InsuredPersonnelCount = dto.InsuredPersonnelCount;
        entry.TotalInsurableWages = dto.TotalInsurableWages;
        entry.DeclaredInsuranceAmount = dto.DeclaredInsuranceAmount;
        entry.PaidDate = dto.PaidDate;
        entry.IsOverrunAcknowledged = dto.IsOverrunAcknowledged;
        entry.OverrunAmountAtEntry = validation.ExceedAmount;
        entry.ReceiptFilePath = dto.ReceiptFilePath ?? entry.ReceiptFilePath;
        entry.Notes = dto.Notes;
        entry.Status = validation.WillExceedCeiling
            ? InsuranceEntryStatus.OverrunApproved
            : dto.Status;

        await _context.SaveChangesAsync(cancellationToken);

        // فراخوانی بلادرنگ موتور ارزیابی هشدارها (قلاب فاز ۴) بدون ایجاد چرخه در تزریق وابستگی
        if (_alertEvaluatorService != null)
        {
            await _alertEvaluatorService.EvaluateContractAlertsAsync(dto.ConstructionContractId, forceResend: false, cancellationToken);
        }

        // نگاشت به DTO تخت جهت جلوگیری از خطای Object Cycle در سریال‌سازی JSON
        return new InsuranceEntryOperationResultDto
        {
            Success = true,
            Message = "ردیف لیست ماهانه بیمه با موفقیت در سیستم ثبت گردید.",
            Entry = InsuranceEntryDto.FromEntity(entry, validation.WillExceedCeiling),
            ValidationResult = validation,
            RequiresAcknowledgment = false
        };
    }

    /// <inheritdoc />
    public async Task<bool> DeleteInsuranceEntryAsync(
        int entryId,
        CancellationToken cancellationToken = default)
    {
        var entry = await _context.ContractInsuranceEntries.FirstOrDefaultAsync(e => e.Id == entryId, cancellationToken);
        if (entry == null)
        {
            return false;
        }

        _context.ContractInsuranceEntries.Remove(entry);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
