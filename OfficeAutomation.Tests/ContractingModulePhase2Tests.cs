using System.Net.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OfficeAutomation.Modules.Contracting.Application.DTOs;
using OfficeAutomation.Modules.Contracting.Application.Services;
using OfficeAutomation.Modules.Contracting.Domain.Entities;
using OfficeAutomation.Modules.Contracting.Domain.Enums;
using OfficeAutomation.Modules.Contracting.Infrastructure.Persistence;
using OfficeAutomation.Modules.Contracting.Infrastructure.Sms;
using Xunit;

namespace OfficeAutomation.Tests;

public sealed class ContractingModulePhase2Tests
{
    private static ContractingDbContext CreateContractingContext(string dbName)
    {
        var options = new DbContextOptionsBuilder<ContractingDbContext>()
            .UseInMemoryDatabase(dbName)
            .EnableSensitiveDataLogging()
            .Options;

        return new ContractingDbContext(options);
    }

    // ── Test 1: Financial Calculator pure deterministic calculation ─────────────
    [Fact]
    public void CalculateFinancials_TenBillionContract_ComputesCorrectRatesAndCeilings()
    {
        using var context = CreateContractingContext(nameof(CalculateFinancials_TenBillionContract_ComputesCorrectRatesAndCeilings));
        var calcService = new ContractingCalculationService(context);

        decimal initialAmount = 10_000_000_000m; // 10 Billion Rials
        decimal contractorRate = 1.6m;
        decimal employerRate = 5.0m;
        decimal retentionRate = 10.0m;
        decimal vatRate = 10.0m;

        var result = calcService.CalculateFinancials(initialAmount, contractorRate, employerRate, retentionRate, vatRate);

        Assert.Equal(10_000_000_000m, result.EffectiveContractAmount);
        Assert.Equal(160_000_000m, result.ContractorInsuranceAmount);      // 1.6% contractor
        Assert.Equal(500_000_000m, result.EmployerInsuranceAmount);        // 5.0% employer
        Assert.Equal(660_000_000m, result.TotalInsuranceCeilingAmount);    // 6.6% total ceiling
        Assert.Equal(1_000_000_000m, result.GoodPerformanceRetentionAmount); // 10% retention
        Assert.Equal(1_000_000_000m, result.VatAmount);                    // 10% VAT
        Assert.Equal(11_000_000_000m, result.TotalAmountWithVat);           // 10B + 1B VAT = 11B
        Assert.Equal(9_840_000_000m, result.EstimatedNetReceivable);        // 11B - 1B retention - 160M contractor ins = 9.84B
    }

    // ── Test 2: Amendments recalculation hook (+2B Rials and +60 days) ───────────
    [Fact]
    public async Task AddAmendment_RecalculatesEffectiveAmountCeilingAndEndDate()
    {
        using var context = CreateContractingContext(nameof(AddAmendment_RecalculatesEffectiveAmountCeilingAndEndDate));
        var calcService = new ContractingCalculationService(context);
        var creditQueryService = new ContractInsuranceCreditQueryService(context);
        var msgBuilder = new ContractingAlertMessageBuilder();
        var smsSender = new ConfigurableSmsSender(
            new TestHttpClientFactory(),
            new OptionsMonitorTest<ContractingSmsOptions>(new ContractingSmsOptions { Provider = "Mock", Enabled = true }),
            NullLogger<ConfigurableSmsSender>.Instance);
        var alertEvaluator = new ContractingAlertEvaluatorService(
            context,
            creditQueryService,
            msgBuilder,
            smsSender,
            NullLogger<ContractingAlertEvaluatorService>.Instance);
        var creditService = new ContractInsuranceCreditService(context, creditQueryService, alertEvaluator);
        var contractingService = new ContractingService(context, calcService, creditService);

        var baseStart = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var baseEnd = new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc);

        var contract = await contractingService.CreateContractAsync(new CreateContractDto
        {
            ContractNumber = "CNT-1405-001",
            Title = "پروژه برج اداری",
            ProjectName = "برج اداری مرکزی",
            EmployerName = "شرکت سرمایه‌گذاری سپهر",
            WorkshopCode = "1234567890",
            ContractRowCode = "001",
            InitialContractAmount = 10_000_000_000m,
            SignDate = baseStart,
            LandHandoverDate = baseStart,
            InitialEndDate = baseEnd,
            InitialDurationDays = 365,
            InsuranceType = ContractingInsuranceType.CivilConstruction_6_6
        });

        Assert.Equal(10_000_000_000m, contract.EffectiveContractAmount);
        Assert.Equal(660_000_000m, contract.TotalInsuranceCeilingAmount);
        Assert.Equal(baseEnd, contract.EffectiveEndDate);

        // Add an approved amendment of +2,000,000,000 Rials and +60 days
        var amendment = await contractingService.AddAmendmentAsync(new CreateAmendmentDto
        {
            ConstructionContractId = contract.Id,
            AmendmentNumber = "AMD-01",
            Title = "الحاقیه افزایش ۲۵ درصدی احجام و تمدید مدت",
            Type = AmendmentType.CombinedFinancialAndTime,
            SignDate = DateTime.UtcNow,
            AmountDelta = 2_000_000_000m,
            DurationDeltaDays = 60,
            IsApproved = true
        });

        // Fetch reloaded contract
        var updatedContract = await context.ConstructionContracts.FindAsync(contract.Id);
        Assert.NotNull(updatedContract);
        Assert.Equal(2_000_000_000m, updatedContract.ApprovedAmendmentsDelta);
        Assert.Equal(12_000_000_000m, updatedContract.EffectiveContractAmount);
        Assert.Equal(792_000_000m, updatedContract.TotalInsuranceCeilingAmount); // 12B * 6.6% = 792,000,000
        Assert.Equal(192_000_000m, updatedContract.ContractorInsuranceAmount);  // 12B * 1.6% = 192,000,000
        Assert.Equal(600_000_000m, updatedContract.EmployerInsuranceAmount);    // 12B * 5.0% = 600,000,000
        Assert.Equal(baseEnd.AddDays(60), updatedContract.EffectiveEndDate);
    }

    // ── Test 3: Preview monthly insurance entry exceeding 660,000,000 ──────────
    [Fact]
    public async Task PreviewInsuranceEntry_ExceedingCeiling_TriggersWillExceedAndAccurateExceedAmount()
    {
        using var context = CreateContractingContext(nameof(PreviewInsuranceEntry_ExceedingCeiling_TriggersWillExceedAndAccurateExceedAmount));
        var calcService = new ContractingCalculationService(context);
        var creditQueryService = new ContractInsuranceCreditQueryService(context);
        var msgBuilder = new ContractingAlertMessageBuilder();
        var smsSender = new ConfigurableSmsSender(
            new TestHttpClientFactory(),
            new OptionsMonitorTest<ContractingSmsOptions>(new ContractingSmsOptions { Provider = "Mock", Enabled = true }),
            NullLogger<ConfigurableSmsSender>.Instance);
        var alertEvaluator = new ContractingAlertEvaluatorService(
            context,
            creditQueryService,
            msgBuilder,
            smsSender,
            NullLogger<ContractingAlertEvaluatorService>.Instance);
        var creditService = new ContractInsuranceCreditService(context, creditQueryService, alertEvaluator);
        var contractingService = new ContractingService(context, calcService, creditService);

        var contract = await contractingService.CreateContractAsync(new CreateContractDto
        {
            ContractNumber = "CNT-PREV-001",
            Title = "پروژه تست پیش‌نمایش بیمه",
            ProjectName = "تست پیش‌نمایش",
            EmployerName = "کارفرمای نمونه",
            WorkshopCode = "9876543210",
            ContractRowCode = "002",
            InitialContractAmount = 10_000_000_000m, // Ceiling = 660,000,000
            InsuranceType = ContractingInsuranceType.CivilConstruction_6_6
        });

        // Proposed monthly insurance = 700,000,000 (> 660,000,000)
        var previewExceed = await creditService.PreviewInsuranceEntryAsync(contract.Id, 700_000_000m);

        Assert.True(previewExceed.WillExceedCeiling);
        Assert.Equal(40_000_000m, previewExceed.ExceedAmount); // 700M - 660M = 40M
        Assert.True(previewExceed.RequiresAcknowledgment);
        Assert.NotNull(previewExceed.WarningMessage);
        Assert.Contains("عبور از سقف", previewExceed.WarningMessage);
        Assert.Contains("40,000,000", previewExceed.WarningMessage);

        // Proposed within ceiling = 500,000,000 (< 660,000,000)
        var previewValid = await creditService.PreviewInsuranceEntryAsync(contract.Id, 500_000_000m);
        Assert.False(previewValid.WillExceedCeiling);
        Assert.Equal(0m, previewValid.ExceedAmount);
        Assert.False(previewValid.RequiresAcknowledgment);
        Assert.Null(previewValid.WarningMessage);
    }

    // ── Test 4: Overrun acknowledgment and real-time alert trigger ─────────────
    [Fact]
    public async Task AddInsuranceEntry_WithoutAck_BlocksOperation_WithAck_SavesAndTriggersAlert()
    {
        using var context = CreateContractingContext(nameof(AddInsuranceEntry_WithoutAck_BlocksOperation_WithAck_SavesAndTriggersAlert));
        var calcService = new ContractingCalculationService(context);
        var creditQueryService = new ContractInsuranceCreditQueryService(context);
        var msgBuilder = new ContractingAlertMessageBuilder();
        var smsSender = new ConfigurableSmsSender(
            new TestHttpClientFactory(),
            new OptionsMonitorTest<ContractingSmsOptions>(new ContractingSmsOptions { Provider = "Mock", Enabled = true }),
            NullLogger<ConfigurableSmsSender>.Instance);
        var alertEvaluator = new ContractingAlertEvaluatorService(
            context,
            creditQueryService,
            msgBuilder,
            smsSender,
            NullLogger<ContractingAlertEvaluatorService>.Instance);
        var creditService = new ContractInsuranceCreditService(context, creditQueryService, alertEvaluator);
        var contractingService = new ContractingService(context, calcService, creditService);

        var contract = await contractingService.CreateContractAsync(new CreateContractDto
        {
            ContractNumber = "CNT-OVR-001",
            Title = "پروژه تست اضافه مصرف",
            ProjectName = "تست اضافه مصرف",
            EmployerName = "کارفرما تست",
            WorkshopCode = "1122334455",
            ContractRowCode = "003",
            InitialContractAmount = 10_000_000_000m, // Ceiling = 660,000,000
            InsuranceType = ContractingInsuranceType.CivilConstruction_6_6
        });

        // Subscribe to alerts
        context.ContractAlertSubscriptions.Add(new ContractAlertSubscription
        {
            ConstructionContractId = contract.Id,
            RecipientFullName = "مدیر پروژه",
            MobileNumber = "09120000000",
            NotifyOnOverrun = true,
            RialWarningThresholdsCsv = "75,90,100",
            DaysWarningThresholdsCsv = "30,15,5",
            IsActive = true
        });
        await context.SaveChangesAsync();

        // 1. Attempt to add 700,000,000 WITHOUT acknowledgment
        var blockedResult = await creditService.AddOrUpdateInsuranceEntryAsync(new SaveInsuranceEntryDto
        {
            ConstructionContractId = contract.Id,
            JalaliYear = 1405,
            JalaliMonth = 8,
            PeriodLabel = "1405/08",
            DeclaredInsuranceAmount = 700_000_000m,
            IsOverrunAcknowledged = false
        });

        Assert.False(blockedResult.Success);
        Assert.True(blockedResult.RequiresAcknowledgment);
        Assert.NotNull(blockedResult.Message);

        // 2. Add with acknowledgment
        var successResult = await creditService.AddOrUpdateInsuranceEntryAsync(new SaveInsuranceEntryDto
        {
            ConstructionContractId = contract.Id,
            JalaliYear = 1405,
            JalaliMonth = 8,
            PeriodLabel = "1405/08",
            DeclaredInsuranceAmount = 700_000_000m,
            IsOverrunAcknowledged = true
        });

        Assert.True(successResult.Success);
        Assert.NotNull(successResult.Entry);
        Assert.Equal(InsuranceEntryStatus.OverrunApproved, successResult.Entry.Status);
        Assert.Equal(40_000_000m, successResult.Entry.OverrunAmountAtEntry);

        // Verify alert was logged in real time
        var alertLogs = await context.ContractAlertLogs.Where(l => l.ConstructionContractId == contract.Id).ToListAsync();
        Assert.NotEmpty(alertLogs);
        Assert.Contains(alertLogs, l => l.MetricType == AlertMetricType.InsuranceRialOverrun);
    }

    // ── Test 5: Burn-Rate insight and Outpacing detection (>15%) ────────────────
    [Fact]
    public async Task GetCreditSummary_DetectsOutpacing_WhenInsuranceOutpacesFinancialProgress()
    {
        using var context = CreateContractingContext(nameof(GetCreditSummary_DetectsOutpacing_WhenInsuranceOutpacesFinancialProgress));
        var calcService = new ContractingCalculationService(context);
        var creditQueryService = new ContractInsuranceCreditQueryService(context);
        var msgBuilder = new ContractingAlertMessageBuilder();
        var smsSender = new ConfigurableSmsSender(
            new TestHttpClientFactory(),
            new OptionsMonitorTest<ContractingSmsOptions>(new ContractingSmsOptions { Provider = "Mock", Enabled = true }),
            NullLogger<ConfigurableSmsSender>.Instance);
        var alertEvaluator = new ContractingAlertEvaluatorService(
            context,
            creditQueryService,
            msgBuilder,
            smsSender,
            NullLogger<ContractingAlertEvaluatorService>.Instance);
        var creditService = new ContractInsuranceCreditService(context, creditQueryService, alertEvaluator);
        var contractingService = new ContractingService(context, calcService, creditService);

        var contract = await contractingService.CreateContractAsync(new CreateContractDto
        {
            ContractNumber = "CNT-BURN-001",
            Title = "پروژه تست نرخ سوخت",
            ProjectName = "تست برن‌ریت",
            EmployerName = "کارفرما تست",
            WorkshopCode = "5566778899",
            ContractRowCode = "004",
            InitialContractAmount = 10_000_000_000m, // Ceiling = 660,000,000
            SignDate = DateTime.UtcNow.AddDays(-100),
            LandHandoverDate = DateTime.UtcNow.AddDays(-100),
            InitialEndDate = DateTime.UtcNow.AddDays(200),
            InitialDurationDays = 300,
            InsuranceType = ContractingInsuranceType.CivilConstruction_6_6
        });

        // Add insurance usage of 330,000,000 (50% of ceiling)
        await creditService.AddOrUpdateInsuranceEntryAsync(new SaveInsuranceEntryDto
        {
            ConstructionContractId = contract.Id,
            JalaliYear = 1405,
            JalaliMonth = 5,
            PeriodLabel = "1405/05",
            DeclaredInsuranceAmount = 330_000_000m,
            IsOverrunAcknowledged = false
        });

        // Add approved progress statement of 2,000,000,000 (20% of 10 Billion)
        context.ContractProgressStatements.Add(new ContractProgressStatement
        {
            ConstructionContractId = contract.Id,
            StatementNumber = "1",
            StatementType = "موقت",
            StatementDate = DateTime.UtcNow,
            ApprovedAmount = 2_000_000_000m,
            GrossCumulativeAmount = 2_000_000_000m
        });
        await context.SaveChangesAsync();

        var summary = await creditService.GetCreditSummaryAsync(contract.Id);

        Assert.Equal(50.0m, summary.RialUsagePercent);       // 330M / 660M = 50%
        Assert.Equal(20.0m, summary.FinancialProgressPercent); // 2B / 10B = 20%
        Assert.Equal(30.0m, summary.OutpacingDeltaPercent);     // 50% - 20% = 30%
        Assert.True(summary.IsInsuranceOutpacingProgress);      // 30% > 15%
        Assert.NotNull(summary.BurnRateInsightMessage);
        Assert.Contains("هشدار نرخ سوخت بیمه", summary.BurnRateInsightMessage);
    }

    // ── Test 6: Bulk import of standard Iranian construction clauses (نشریه ۴۳۱۱) ─
    [Fact]
    public async Task BulkImportStandardGeneralConditions_ImportsAllArticlesWithoutDuplicates()
    {
        using var context = CreateContractingContext(nameof(BulkImportStandardGeneralConditions_ImportsAllArticlesWithoutDuplicates));
        var calcService = new ContractingCalculationService(context);
        var creditQueryService = new ContractInsuranceCreditQueryService(context);
        var msgBuilder = new ContractingAlertMessageBuilder();
        var smsSender = new ConfigurableSmsSender(
            new TestHttpClientFactory(),
            new OptionsMonitorTest<ContractingSmsOptions>(new ContractingSmsOptions { Provider = "Mock", Enabled = true }),
            NullLogger<ConfigurableSmsSender>.Instance);
        var alertEvaluator = new ContractingAlertEvaluatorService(
            context,
            creditQueryService,
            msgBuilder,
            smsSender,
            NullLogger<ContractingAlertEvaluatorService>.Instance);
        var creditService = new ContractInsuranceCreditService(context, creditQueryService, alertEvaluator);
        var contractingService = new ContractingService(context, calcService, creditService);

        var contract = await contractingService.CreateContractAsync(new CreateContractDto
        {
            ContractNumber = "CNT-4311-001",
            Title = "پروژه شرایط عمومی ۴۳۱۱",
            ProjectName = "تست نشریه ۴۳۱۱",
            EmployerName = "سازمان مدیریت و برنامه‌ریزی",
            WorkshopCode = "3344556677",
            ContractRowCode = "005",
            InitialContractAmount = 5_000_000_000m
        });

        // First import
        var importedCount = await contractingService.BulkImportStandardGeneralConditionsAsync(contract.Id);
        Assert.True(importedCount >= 18);

        var clauses = await contractingService.GetClausesAsync(contract.Id);
        Assert.Equal(importedCount, clauses.Count);
        Assert.Contains(clauses, c => c.ClauseNumber == "ماده ۲۹"); // ۲۵ درصد افزایش مقادیر
        Assert.Contains(clauses, c => c.ClauseNumber == "ماده ۳۸"); // مفاصاحساب تامین اجتماعی
        Assert.Contains(clauses, c => c.ClauseNumber == "ماده ۳۴"); // تضمین انجام تعهدات

        // Second import should not duplicate clauses
        var duplicateCount = await contractingService.BulkImportStandardGeneralConditionsAsync(contract.Id);
        Assert.Equal(0, duplicateCount);

        var clausesAfterSecondImport = await contractingService.GetClausesAsync(contract.Id);
        Assert.Equal(importedCount, clausesAfterSecondImport.Count);
    }

    // ── Test 7: Dashboard Summary & Watchlist aggregation ───────────────────────
    [Fact]
    public async Task GetDashboardSummary_AggregatesMetricsAndSortsWatchlistBySeverity()
    {
        using var context = CreateContractingContext(nameof(GetDashboardSummary_AggregatesMetricsAndSortsWatchlistBySeverity));
        var calcService = new ContractingCalculationService(context);
        var creditQueryService = new ContractInsuranceCreditQueryService(context);
        var msgBuilder = new ContractingAlertMessageBuilder();
        var smsSender = new ConfigurableSmsSender(
            new TestHttpClientFactory(),
            new OptionsMonitorTest<ContractingSmsOptions>(new ContractingSmsOptions { Provider = "Mock", Enabled = true }),
            NullLogger<ConfigurableSmsSender>.Instance);
        var alertEvaluator = new ContractingAlertEvaluatorService(
            context,
            creditQueryService,
            msgBuilder,
            smsSender,
            NullLogger<ContractingAlertEvaluatorService>.Instance);
        var creditService = new ContractInsuranceCreditService(context, creditQueryService, alertEvaluator);
        var contractingService = new ContractingService(context, calcService, creditService);

        // Contract 1: Normal healthy contract
        await contractingService.CreateContractAsync(new CreateContractDto
        {
            ContractNumber = "CNT-DASH-01",
            Title = "پروژه عادی",
            ProjectName = "پروژه ۱",
            EmployerName = "کارفرما ۱",
            WorkshopCode = "1111111111",
            ContractRowCode = "001",
            InitialContractAmount = 10_000_000_000m,
            InitialEndDate = DateTime.UtcNow.AddDays(200),
            Status = ContractingProjectStatus.Active
        });

        // Contract 2: Overrun contract
        var overrunContract = await contractingService.CreateContractAsync(new CreateContractDto
        {
            ContractNumber = "CNT-DASH-02",
            Title = "پروژه مازاد بر سقف",
            ProjectName = "پروژه ۲",
            EmployerName = "کارفرما ۲",
            WorkshopCode = "2222222222",
            ContractRowCode = "002",
            InitialContractAmount = 10_000_000_000m, // Ceiling = 660,000,000
            InitialEndDate = DateTime.UtcNow.AddDays(150),
            Status = ContractingProjectStatus.Active
        });
        await creditService.AddOrUpdateInsuranceEntryAsync(new SaveInsuranceEntryDto
        {
            ConstructionContractId = overrunContract.Id,
            JalaliYear = 1405,
            JalaliMonth = 6,
            DeclaredInsuranceAmount = 750_000_000m, // Overrun by 90,000,000
            IsOverrunAcknowledged = true
        });

        // Contract 3: Expiring soon (within 20 days)
        await contractingService.CreateContractAsync(new CreateContractDto
        {
            ContractNumber = "CNT-DASH-03",
            Title = "پروژه در شرف انقضا",
            ProjectName = "پروژه ۳",
            EmployerName = "کارفرما ۳",
            WorkshopCode = "3333333333",
            ContractRowCode = "003",
            InitialContractAmount = 5_000_000_000m,
            InitialEndDate = DateTime.UtcNow.AddDays(15),
            Status = ContractingProjectStatus.Active
        });

        var summary = await contractingService.GetDashboardSummaryAsync();

        Assert.Equal(3, summary.TotalActiveContracts);
        Assert.Equal(25_000_000_000m, summary.TotalEffectiveContractValue);
        Assert.True(summary.CriticalRialCreditContractsCount >= 1);
        Assert.True(summary.ExpiringSoonContractsCount >= 1);
        Assert.NotEmpty(summary.Watchlist);

        // Highest risk contract in watchlist should be the overrun contract (score >= 1000)
        var topRisk = summary.Watchlist.First();
        Assert.Equal(overrunContract.Id, topRisk.ContractId);
        Assert.Equal(ContractCreditHealthStatus.Overrun, topRisk.RialHealthStatus);
    }

    private class TestHttpClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new HttpClient();
    }

    private class OptionsMonitorTest<T> : IOptionsMonitor<T> where T : class
    {
        public OptionsMonitorTest(T currentValue) => CurrentValue = currentValue;
        public T CurrentValue { get; }
        public T Get(string? name) => CurrentValue;
        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }
}
