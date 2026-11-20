using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OfficeAutomation.Modules.Contracting.Application.DTOs;
using OfficeAutomation.Modules.Contracting.Application.Services;
using OfficeAutomation.Modules.Contracting.Domain.Entities;
using OfficeAutomation.Modules.Contracting.Domain.Enums;
using OfficeAutomation.Modules.Contracting.Infrastructure.Persistence;
using OfficeAutomation.Modules.Contracting.Infrastructure.Sms;
using OfficeAutomation.Modules.Office.Infrastructure.Persistence;
using OfficeAutomation.Services;
using Xunit;

namespace OfficeAutomation.Tests;

public sealed class ContractingModulePhase4Tests
{
    private static ContractingDbContext CreateContractingContext(string dbName)
    {
        var options = new DbContextOptionsBuilder<ContractingDbContext>()
            .UseInMemoryDatabase(dbName)
            .EnableSensitiveDataLogging()
            .Options;

        return new ContractingDbContext(options);
    }

    private static OfficeDbContext CreateOfficeContext(string dbName)
    {
        var options = new DbContextOptionsBuilder<OfficeDbContext>()
            .UseInMemoryDatabase(dbName)
            .EnableSensitiveDataLogging()
            .Options;

        return new OfficeDbContext(options);
    }

    private class TestHttpClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new();
    }

    private class OptionsMonitorTest<T> : IOptionsMonitor<T> where T : class
    {
        public OptionsMonitorTest(T value) => CurrentValue = value;
        public T CurrentValue { get; }
        public T Get(string? name) => CurrentValue;
        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }

    // ── Test 1: Mobile number normalization (Iranian formats) ───────────────────
    [Theory]
    [InlineData("09123456789", "09123456789")]
    [InlineData("+989123456789", "09123456789")]
    [InlineData("00989123456789", "09123456789")]
    [InlineData("989123456789", "09123456789")]
    [InlineData("9123456789", "09123456789")]
    [InlineData("0912-345-6789", "09123456789")]
    [InlineData(" 0912 345 6789 ", "09123456789")]
    [InlineData("+98 (912) 345-6789", "09123456789")]
    public void NormalizeMobileNumber_ValidIranianNumbers_ReturnsStandardFormat(string input, string expected)
    {
        var sender = new ConfigurableSmsSender(
            new TestHttpClientFactory(),
            new OptionsMonitorTest<ContractingSmsOptions>(new ContractingSmsOptions()),
            NullLogger<ConfigurableSmsSender>.Instance);

        var result = sender.NormalizeMobileNumber(input);
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("02188888888")] // Landline
    [InlineData("12345678")]    // Too short
    [InlineData("abcdefghijk")] // Non-numeric
    [InlineData("")]            // Empty
    [InlineData(null)]          // Null
    public void NormalizeMobileNumber_InvalidNumbers_ReturnsNull(string? input)
    {
        var sender = new ConfigurableSmsSender(
            new TestHttpClientFactory(),
            new OptionsMonitorTest<ContractingSmsOptions>(new ContractingSmsOptions()),
            NullLogger<ConfigurableSmsSender>.Instance);

        var result = sender.NormalizeMobileNumber(input);
        Assert.Null(result);
    }

    // ── Test 2: Persian Alert Message Builder templates ─────────────────────────
    [Fact]
    public void AlertMessageBuilder_BuildsRequiredTemplatesWithCorrectNumbersAndDates()
    {
        var builder = new ContractingAlertMessageBuilder();
        var contract = new ConstructionContract
        {
            ProjectName = "مجتمع پتروشیمی خلیج فارس",
            ContractRowCode = "015",
            TotalInsuranceRate = 6.6m,
            EffectiveContractAmount = 10_000_000_000m,
            TotalInsuranceCeilingAmount = 660_000_000m,
            InitialEndDate = new DateTime(2026, 12, 21) // 1405/09/30
        };

        var creditSummary = new ContractInsuranceCreditSummaryDto
        {
            TotalInsuranceCeiling = 660_000_000m,
            TotalUsedInsurance = 600_000_000m,
            RemainingRialCredit = 60_000_000m,
            RialUsagePercent = 90.9m,
            IsOverrun = false,
            OverrunAmount = 0m
        };

        // 1. Rial Threshold Template
        var thresholdMsg = builder.BuildRialThresholdMessage(contract, creditSummary);
        Assert.Contains("هشدار اعتبار بیمه", thresholdMsg);
        Assert.Contains("مجتمع پتروشیمی خلیج فارس", thresholdMsg);
        Assert.Contains("ردیف پیمان 015", thresholdMsg);
        Assert.Contains("6.6%", thresholdMsg);
        Assert.Contains("660,000,000", thresholdMsg);
        Assert.Contains("90.9%", thresholdMsg);
        Assert.Contains("60,000,000", thresholdMsg);

        // 2. Rial Overrun Template
        creditSummary.RialUsagePercent = 107.5m;
        creditSummary.OverrunAmount = 50_000_000m;
        var overrunMsg = builder.BuildRialOverrunMessage(contract, creditSummary);
        Assert.Contains("هشدار بحرانی عبور از سقف بیمه", overrunMsg);
        Assert.Contains("مجتمع پتروشیمی خلیج فارس", overrunMsg);
        Assert.Contains("107.5%", overrunMsg);
        Assert.Contains("50,000,000", overrunMsg);

        // 3. Time Remaining Template
        var timeRemainingMsg = builder.BuildTimeRemainingMessage(contract, 10);
        Assert.Contains("هشدار اعتبار زمانی", timeRemainingMsg);
        Assert.Contains("10 روز دیگر", timeRemainingMsg);
        Assert.Contains("1405/09/30", timeRemainingMsg);

        // 4. Time Expired Template
        var timeExpiredMsg = builder.BuildTimeExpiredMessage(contract, 5);
        Assert.Contains("هشدار انقضای ردیف پیمان", timeExpiredMsg);
        Assert.Contains("5 روز گذشته", timeExpiredMsg);
        Assert.Contains("1405/09/30", timeExpiredMsg);
    }

    // ── Test 3: Multi-channel dispatch (In-App + SMS) and Deduplication ─────────
    [Fact]
    public async Task EvaluateContractAlerts_DispatchesMultiChannel_AndDeduplicatesProperly()
    {
        var dbName = nameof(EvaluateContractAlerts_DispatchesMultiChannel_AndDeduplicatesProperly);
        using var contractingContext = CreateContractingContext(dbName);
        using var officeContext = CreateOfficeContext(dbName);

        var smsSender = new ConfigurableSmsSender(
            new TestHttpClientFactory(),
            new OptionsMonitorTest<ContractingSmsOptions>(new ContractingSmsOptions { Provider = "Mock", Enabled = true }),
            NullLogger<ConfigurableSmsSender>.Instance);

        var messageBuilder = new ContractingAlertMessageBuilder();
        var creditQueryService = new ContractInsuranceCreditQueryService(contractingContext);
        var creditService = new ContractInsuranceCreditService(contractingContext, creditQueryService);
        var notificationService = new NotificationService(officeContext);

        var evaluatorService = new ContractingAlertEvaluatorService(
            contractingContext,
            creditQueryService,
            messageBuilder,
            smsSender,
            NullLogger<ContractingAlertEvaluatorService>.Instance,
            notificationService);

        var contract = new ConstructionContract
        {
            ContractNumber = "CNT-MULTI-01",
            Title = "پروژه بیمارستان البرز",
            ProjectName = "بیمارستان البرز",
            WorkshopCode = "1234567890",
            ContractRowCode = "001",
            InitialContractAmount = 10_000_000_000m,
            EffectiveContractAmount = 10_000_000_000m,
            TotalInsuranceCeilingAmount = 660_000_000m,
            TotalInsuranceRate = 6.6m,
            Status = ContractingProjectStatus.Active
        };
        contractingContext.ConstructionContracts.Add(contract);
        await contractingContext.SaveChangesAsync();

        // Subscribe a user with Channel = Both
        var subscription = new ContractAlertSubscription
        {
            ConstructionContractId = contract.Id,
            UserId = "user-test-123",
            RecipientFullName = "مهندس علوی",
            MobileNumber = "09129999999",
            Channel = AlertChannel.Both,
            RialWarningThresholdsCsv = "75,90,100",
            DaysWarningThresholdsCsv = "30,10,0",
            NotifyOnOverrun = true,
            IsActive = true
        };
        contractingContext.ContractAlertSubscriptions.Add(subscription);
        await contractingContext.SaveChangesAsync();

        // Add insurance usage of 600,000,000 (90.9% -> crosses 90% threshold)
        contractingContext.ContractInsuranceEntries.Add(new ContractInsuranceEntry
        {
            ConstructionContractId = contract.Id,
            JalaliYear = 1405,
            JalaliMonth = 8,
            PeriodLabel = "1405/08",
            DeclaredInsuranceAmount = 600_000_000m,
            Status = InsuranceEntryStatus.Submitted
        });
        await contractingContext.SaveChangesAsync();

        // 1. First evaluation: should trigger both In-App and SMS
        var firstResult = await evaluatorService.EvaluateContractAlertsAsync(contract.Id, forceResend: false);

        Assert.Equal(2, firstResult.TriggeredAlertsCount);
        Assert.Equal(1, firstResult.InAppSentCount);
        Assert.Equal(1, firstResult.SmsSentCount);

        // Verify In-App Notification in OfficeDbContext
        var inAppNotification = await officeContext.Notifications.FirstOrDefaultAsync(n => n.RecipientUserId == "user-test-123");
        Assert.NotNull(inAppNotification);
        Assert.Contains("بیمارستان البرز", inAppNotification.Message);

        // Verify ContractAlertLogs in ContractingDbContext
        var logs = await contractingContext.ContractAlertLogs.Where(l => l.ConstructionContractId == contract.Id).ToListAsync();
        Assert.Equal(2, logs.Count);
        Assert.Contains(logs, l => l.Channel == AlertChannel.InApp && l.IsSuccess);
        Assert.Contains(logs, l => l.Channel == AlertChannel.Sms && l.IsSuccess);

        // 2. Second evaluation (without forceResend): Deduplication prevents repeated alerts!
        var secondResult = await evaluatorService.EvaluateContractAlertsAsync(contract.Id, forceResend: false);
        Assert.Equal(0, secondResult.TriggeredAlertsCount);
        Assert.Equal(0, secondResult.InAppSentCount);
        Assert.Equal(0, secondResult.SmsSentCount);

        // 3. Third evaluation (with forceResend = true): "Send Alert Now" test button bypasses deduplication
        var forceResult = await evaluatorService.EvaluateContractAlertsAsync(contract.Id, forceResend: true);
        Assert.Equal(2, forceResult.TriggeredAlertsCount);
        Assert.Equal(1, forceResult.InAppSentCount);
        Assert.Equal(1, forceResult.SmsSentCount);
    }
}
