using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OfficeAutomation.Hubs;
using OfficeAutomation.Models;
using OfficeAutomation.Modules.Contracting.Application.DTOs;
using OfficeAutomation.Modules.Contracting.Domain.Entities;
using OfficeAutomation.Modules.Contracting.Domain.Enums;
using OfficeAutomation.Modules.Contracting.Infrastructure.Persistence;
using OfficeAutomation.Modules.Contracting.Infrastructure.Sms;
using OfficeAutomation.Services;

namespace OfficeAutomation.Modules.Contracting.Application.Services;

/// <summary>
/// پیاده‌سازی موتور ارزیابی چندکاناله هشدارهای پیمانکاری با پشتیبانی از اعلان‌های درون‌برنامه‌ای، SignalR و پیامک
/// </summary>
public class ContractingAlertEvaluatorService : IContractingAlertEvaluatorService
{
    private readonly ContractingDbContext _context;
    private readonly NotificationService? _notificationService;
    private readonly IContractInsuranceCreditQueryService _creditQueryService;
    private readonly IContractingAlertMessageBuilder _messageBuilder;
    private readonly IContractingSmsSender _smsSender;
    private readonly IHubContext<AutomationHub>? _hubContext;
    private readonly ILogger<ContractingAlertEvaluatorService> _logger;

    public ContractingAlertEvaluatorService(
        ContractingDbContext context,
        IContractInsuranceCreditQueryService creditQueryService,
        IContractingAlertMessageBuilder messageBuilder,
        IContractingSmsSender smsSender,
        ILogger<ContractingAlertEvaluatorService> logger,
        NotificationService? notificationService = null,
        IHubContext<AutomationHub>? hubContext = null)
    {
        _context = context;
        _creditQueryService = creditQueryService;
        _messageBuilder = messageBuilder;
        _smsSender = smsSender;
        _logger = logger;
        _notificationService = notificationService;
        _hubContext = hubContext;
    }

    /// <inheritdoc />
    public async Task<ContractAlertEvaluationResultDto> EvaluateContractAlertsAsync(
        int contractId,
        bool forceResend = false,
        CancellationToken cancellationToken = default)
    {
        var contract = await _context.ConstructionContracts
            .Include(c => c.AlertSubscriptions.Where(s => s.IsActive))
            .Include(c => c.AlertLogs)
            .FirstOrDefaultAsync(c => c.Id == contractId && !c.IsDeleted, cancellationToken);

        if (contract == null || !contract.AlertSubscriptions.Any())
        {
            return new ContractAlertEvaluationResultDto
            {
                ContractId = contractId,
                ContractTitle = contract?.Title ?? string.Empty
            };
        }

        var creditSummary = await _creditQueryService.GetCreditSummaryAsync(contractId, cancellationToken);
        var result = new ContractAlertEvaluationResultDto
        {
            ContractId = contract.Id,
            ContractTitle = contract.Title
        };

        var effectiveEnd = contract.EffectiveEndDate ?? contract.InitialEndDate;
        int remainingDays = creditSummary.RemainingDays;
        bool isExpired = creditSummary.IsTimeExpired;
        var endTag = effectiveEnd.HasValue ? effectiveEnd.Value.ToString("yyyyMMdd") : "NOEND";

        foreach (var sub in contract.AlertSubscriptions)
        {
            // ── ۱. هشدار بحرانی اضافه مصرف مازاد بر سقف (Overrun) ─────────────────
            if (creditSummary.IsOverrun && sub.NotifyOnOverrun)
            {
                var overrunKey = $"OVERRUN_EFF_{contract.EffectiveContractAmount:0}_CEIL_{contract.TotalInsuranceCeilingAmount:0}";
                var message = _messageBuilder.BuildRialOverrunMessage(contract, creditSummary);

                await DispatchAlertIfEligibleAsync(
                    contract, sub, AlertMetricType.InsuranceRialOverrun, overrunKey,
                    message, NotificationSeverity.Danger, forceResend, result, cancellationToken);
            }

            // ── ۲. هشدارهای آستانه درصد مصرف ریالی ──────────────────────────────
            if (!string.IsNullOrWhiteSpace(sub.RialWarningThresholdsCsv))
            {
                var thresholds = sub.RialWarningThresholdsCsv
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Select(s => decimal.TryParse(s, out var v) ? v : (decimal?)null)
                    .Where(v => v.HasValue)
                    .Select(v => v!.Value)
                    .OrderByDescending(v => v);

                foreach (var threshold in thresholds)
                {
                    if (creditSummary.RialUsagePercent >= threshold)
                    {
                        var thresholdKey = $"RIAL_{threshold:0}_EFF_{contract.EffectiveContractAmount:0}";
                        var message = _messageBuilder.BuildRialThresholdMessage(contract, creditSummary);

                        await DispatchAlertIfEligibleAsync(
                            contract, sub, AlertMetricType.InsuranceRialUsagePercent, thresholdKey,
                            message, threshold >= 90m ? NotificationSeverity.Danger : NotificationSeverity.Warning,
                            forceResend, result, cancellationToken);

                        break; // ارسال تنها برای بالاترین آستانه گذرانده‌شده
                    }
                }
            }

            // ── ۳. هشدارهای اعتبار زمانی پیمان ───────────────────────────────────
            if (effectiveEnd.HasValue)
            {
                if (isExpired)
                {
                    var expiredKey = $"EXPIRED_END_{endTag}";
                    var overdueDays = Math.Abs(remainingDays);
                    var message = _messageBuilder.BuildTimeExpiredMessage(contract, overdueDays);

                    await DispatchAlertIfEligibleAsync(
                        contract, sub, AlertMetricType.InsuranceTimeExpired, expiredKey,
                        message, NotificationSeverity.Danger, forceResend, result, cancellationToken);
                }
                else if (!string.IsNullOrWhiteSpace(sub.DaysWarningThresholdsCsv))
                {
                    var dayThresholds = sub.DaysWarningThresholdsCsv
                        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                        .Select(s => int.TryParse(s, out var v) ? v : (int?)null)
                        .Where(v => v.HasValue)
                        .Select(v => v!.Value)
                        .OrderBy(v => v);

                    foreach (var dayLimit in dayThresholds)
                    {
                        if (remainingDays <= dayLimit)
                        {
                            var daysKey = $"DAYS_{dayLimit}_END_{endTag}";
                            var message = _messageBuilder.BuildTimeRemainingMessage(contract, remainingDays);

                            await DispatchAlertIfEligibleAsync(
                                contract, sub, AlertMetricType.InsuranceTimeRemainingDays, daysKey,
                                message, remainingDays <= 10 ? NotificationSeverity.Danger : NotificationSeverity.Warning,
                                forceResend, result, cancellationToken);

                            break;
                        }
                    }
                }
            }
        }

        await _context.SaveChangesAsync(cancellationToken);

        return result;
    }

    /// <inheritdoc />
    public async Task<List<ContractAlertEvaluationResultDto>> EvaluateAllActiveContractsAsync(CancellationToken cancellationToken = default)
    {
        var activeContractIds = await _context.ConstructionContracts
            .AsNoTracking()
            .Where(c => !c.IsDeleted && c.Status != ContractingProjectStatus.Closed && c.Status != ContractingProjectStatus.Terminated)
            .Select(c => c.Id)
            .ToListAsync(cancellationToken);

        var results = new List<ContractAlertEvaluationResultDto>();

        foreach (var id in activeContractIds)
        {
            try
            {
                var r = await EvaluateContractAlertsAsync(id, false, cancellationToken);
                if (r.TriggeredAlertsCount > 0)
                {
                    results.Add(r);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error evaluating daily alerts for contract {ContractId}", id);
            }
        }

        return results;
    }

    private async Task DispatchAlertIfEligibleAsync(
        ConstructionContract contract,
        ContractAlertSubscription sub,
        AlertMetricType metricType,
        string thresholdKey,
        string messageBody,
        string severity,
        bool forceResend,
        ContractAlertEvaluationResultDto evaluationResult,
        CancellationToken ct)
    {
        var shouldSendInApp = sub.Channel == AlertChannel.InApp || sub.Channel == AlertChannel.Both;
        var shouldSendSms = sub.Channel == AlertChannel.Sms || sub.Channel == AlertChannel.Both;

        // بررسی ارسال درون‌برنامه‌ای با مکانیزم Deduplication
        if (shouldSendInApp)
        {
            var alreadyLogged = !forceResend && contract.AlertLogs.Any(l =>
                l.SubscriptionId == sub.Id &&
                l.ThresholdKey == thresholdKey &&
                l.Channel == AlertChannel.InApp);

            if (!alreadyLogged)
            {
                // ایجاد اعلان پایدار در سیستم اعلان‌ها
                if (!string.IsNullOrWhiteSpace(sub.UserId) && _notificationService != null)
                {
                    await _notificationService.CreateAsync(
                        recipientUserId: sub.UserId,
                        title: metricType switch
                        {
                            AlertMetricType.InsuranceRialOverrun => "هشدار بحرانی اضافه مصرف بیمه",
                            AlertMetricType.InsuranceTimeExpired => "هشدار انقضای مهلت ردیف پیمان",
                            _ => "هشدار پیمانکاری ساختمانی"
                        },
                        message: messageBody,
                        severity: severity,
                        linkUrl: $"/Contracts/Details/{contract.Id}",
                        sourceModule: "Contracting",
                        sourceEntityType: "ConstructionContract",
                        sourceEntityId: contract.Id,
                        cancellationToken: ct);
                }

                // ارسال Push بلادرنگ از طریق SignalR
                if (!string.IsNullOrWhiteSpace(sub.UserId) && _hubContext != null)
                {
                    try
                    {
                        await _hubContext.Clients
                            .Group(AutomationHub.UserGroup(sub.UserId))
                            .SendAsync("ReceiveContractAlert", new
                            {
                                contractId = contract.Id,
                                contractTitle = contract.Title,
                                message = messageBody,
                                severity
                            }, ct);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "SignalR dispatch failed for user {UserId}", sub.UserId);
                    }
                }

                // ثبت لاگ تغییرناپذیر
                var log = new ContractAlertLog
                {
                    ConstructionContractId = contract.Id,
                    SubscriptionId = sub.Id,
                    UserId = sub.UserId,
                    MobileNumber = sub.MobileNumber,
                    MetricType = metricType,
                    ThresholdKey = thresholdKey,
                    Channel = AlertChannel.InApp,
                    MessageBody = messageBody,
                    IsSuccess = true,
                    ProviderResponse = "In-App Notification & SignalR dispatched successfully",
                    SentAtUtc = DateTime.UtcNow
                };

                contract.AlertLogs.Add(log);
                _context.ContractAlertLogs.Add(log);

                evaluationResult.InAppSentCount++;
                evaluationResult.TriggeredAlertsCount++;
                evaluationResult.DispatchedMessages.Add($"[In-App] {messageBody}");
            }
        }

        // بررسی ارسال پیامک با مکانیزم Deduplication
        if (shouldSendSms)
        {
            var alreadyLogged = !forceResend && contract.AlertLogs.Any(l =>
                l.SubscriptionId == sub.Id &&
                l.ThresholdKey == thresholdKey &&
                l.Channel == AlertChannel.Sms);

            if (!alreadyLogged)
            {
                var smsResult = await _smsSender.SendAsync(sub.MobileNumber, messageBody, ct);

                var log = new ContractAlertLog
                {
                    ConstructionContractId = contract.Id,
                    SubscriptionId = sub.Id,
                    UserId = sub.UserId,
                    MobileNumber = sub.MobileNumber,
                    MetricType = metricType,
                    ThresholdKey = thresholdKey,
                    Channel = AlertChannel.Sms,
                    MessageBody = messageBody,
                    IsSuccess = smsResult.IsSuccess,
                    ProviderResponse = smsResult.ResponseRaw ?? smsResult.ErrorMessage,
                    SentAtUtc = DateTime.UtcNow
                };

                contract.AlertLogs.Add(log);
                _context.ContractAlertLogs.Add(log);

                evaluationResult.SmsSentCount++;
                evaluationResult.TriggeredAlertsCount++;
                evaluationResult.DispatchedMessages.Add($"[SMS -> {sub.MobileNumber}] {messageBody}");
            }
        }
    }
}
