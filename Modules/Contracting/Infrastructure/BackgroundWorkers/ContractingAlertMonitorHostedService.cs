using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OfficeAutomation.Modules.Contracting.Application.Services;

namespace OfficeAutomation.Modules.Contracting.Infrastructure.BackgroundWorkers;

/// <summary>
/// سرویس پس‌زمینه روزانه جهت پایش اعتبار زمانی، سررسید تضامین و اعتبار ریالی بیمه کلیه قراردادهای فعال
/// </summary>
public class ContractingAlertMonitorHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ContractingAlertMonitorHostedService> _logger;
    private DateOnly _lastRunDate = DateOnly.MinValue;

    public ContractingAlertMonitorHostedService(
        IServiceScopeFactory scopeFactory,
        ILogger<ContractingAlertMonitorHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Contracting Alert Monitor Background Worker started.");

        // تأخیر اولیه اندک جهت استقرار کامل برنامه در زمان Startup
        await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var tehranTime = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(
                    DateTime.UtcNow,
                    "Iran Standard Time");

                var today = DateOnly.FromDateTime(tehranTime);

                // اجرای جاب روزانه پس از ساعت 08:30 صبح به وقت تهران
                var scheduledHour = 8;
                var scheduledMinute = 30;
                var isPastScheduledTime = tehranTime.Hour > scheduledHour ||
                                          (tehranTime.Hour == scheduledHour && tehranTime.Minute >= scheduledMinute);

                if (isPastScheduledTime && _lastRunDate < today)
                {
                    _logger.LogInformation("Starting scheduled daily contracting alert evaluation for date: {Date}", today);
                    await RunDailyEvaluationAsync(stoppingToken);
                    _lastRunDate = today;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error in ContractingAlertMonitorHostedService execution loop");
            }

            // بررسی مجدد هر ۱۵ دقیقه
            await Task.Delay(TimeSpan.FromMinutes(15), stoppingToken);
        }

        _logger.LogInformation("Contracting Alert Monitor Background Worker stopped.");
    }

    public async Task RunDailyEvaluationAsync(CancellationToken ct = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var evaluator = scope.ServiceProvider.GetRequiredService<IContractingAlertEvaluatorService>();

        var results = await evaluator.EvaluateAllActiveContractsAsync(ct);
        int totalTriggered = results.Sum(r => r.TriggeredAlertsCount);
        int totalSms = results.Sum(r => r.SmsSentCount);
        int totalInApp = results.Sum(r => r.InAppSentCount);

        _logger.LogInformation(
            "Contracting Daily Alert Evaluation finished: Evaluated={EvaluatedContracts}, TotalTriggered={Triggered}, SMS={Sms}, InApp={InApp}",
            results.Count, totalTriggered, totalSms, totalInApp);
    }
}
