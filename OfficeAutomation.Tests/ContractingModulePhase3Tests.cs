using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OfficeAutomation.Modules.Contracting.Application.DTOs;
using OfficeAutomation.Modules.Contracting.Application.Services;
using OfficeAutomation.Modules.Contracting.Domain.Entities;
using OfficeAutomation.Modules.Contracting.Domain.Enums;
using OfficeAutomation.Modules.Contracting.Infrastructure.Persistence;
using OfficeAutomation.Modules.Contracting.Infrastructure.Rahkaran;
using Xunit;

namespace OfficeAutomation.Tests;

public sealed class ContractingModulePhase3Tests
{
    private static ContractingDbContext CreateContractingContext(string dbName)
    {
        var options = new DbContextOptionsBuilder<ContractingDbContext>()
            .UseInMemoryDatabase(dbName)
            .EnableSensitiveDataLogging()
            .Options;

        return new ContractingDbContext(options);
    }

    private class TestRahkaranClient : IRahkaranClient
    {
        public List<RahkaranStatementRowDto> StatementsToReturn { get; set; } = [];
        public bool ThrowException { get; set; }

        public Task<List<RahkaranStatementRowDto>> FetchStatementsAsync(
            string? dlCode,
            string? contractCode,
            CancellationToken cancellationToken = default)
        {
            if (ThrowException)
            {
                throw new InvalidOperationException("ارتباط با سرور پایگاه داده راهکاران برقرار نشد (Timeout/Network unreachable).");
            }

            return Task.FromResult(StatementsToReturn);
        }

        public Task<(bool Success, string Message, int SampleCount)> TestConnectionAsync(
            string? connectionStringOverride,
            string? queryTemplateOverride,
            CancellationToken cancellationToken = default)
        {
            if (ThrowException)
            {
                return Task.FromResult((false, "خطا در اتصال به راهکاران", 0));
            }

            return Task.FromResult((true, "تست اتصال موفقیت‌آمیز بود.", StatementsToReturn.Count));
        }
    }

    // ── Test 1: Idempotent Upsert (Insert on first sync, update on repeated sync) ─
    [Fact]
    public async Task SyncContractStatements_IdempotentUpsert_UpdatesWithoutDuplicates()
    {
        using var context = CreateContractingContext(nameof(SyncContractStatements_IdempotentUpsert_UpdatesWithoutDuplicates));
        var client = new TestRahkaranClient();
        var options = new OptionsMonitorTest<RahkaranOptions>(new RahkaranOptions { RoundingTolerance = 1000m });
        var syncService = new RahkaranProgressStatementSyncService(context, client, options, NullLogger<RahkaranProgressStatementSyncService>.Instance);

        var contract = new ConstructionContract
        {
            ContractNumber = "CNT-RAH-001",
            Title = "پروژه بیمارستان",
            ProjectName = "بیمارستان ۱۰۰ تختخوابی",
            EmployerName = "وزارت بهداشت",
            WorkshopCode = "1234567890",
            ContractRowCode = "001",
            RahkaranDetailCode = "DL-1001",
            RahkaranContractCode = "CTR-888",
            InitialContractAmount = 10_000_000_000m,
            EffectiveContractAmount = 10_000_000_000m,
            GoodPerformanceRetentionRate = 10.0m,
            VatRate = 10.0m,
            EmployerInsuranceRate = 5.0m
        };
        context.ConstructionContracts.Add(contract);
        await context.SaveChangesAsync();

        // 1. Initial statement in Rahkaran
        client.StatementsToReturn =
        [
            new RahkaranStatementRowDto
            {
                ExternalStatementId = "STMT-001",
                StatementNumber = "1",
                StatementType = "موقت",
                StatementDate = new DateTime(2026, 5, 1),
                GrossCumulativeAmount = 1_000_000_000m,
                CurrentPeriodGrossAmount = 1_000_000_000m,
                ApprovedAmount = 1_000_000_000m,
                RetentionDeductionAmount = 100_000_000m,       // 10%
                VatAmount = 100_000_000m,                      // 10%
                EmployerInsuranceWithheldAmount = 50_000_000m, // 5%
                NetPayableAmount = 950_000_000m,
                RahkaranVoucherNumber = "SANAD-101",
                RahkaranVoucherDate = new DateTime(2026, 5, 2)
            }
        ];

        var firstSync = await syncService.SyncContractStatementsAsync(contract.Id);

        Assert.True(firstSync.Success);
        Assert.Equal(1, firstSync.InsertedCount);
        Assert.Equal(0, firstSync.UpdatedCount);
        Assert.Equal(0, firstSync.DiscrepancyCount);

        var savedStatements = await context.ContractProgressStatements.Where(s => s.ConstructionContractId == contract.Id).ToListAsync();
        Assert.Single(savedStatements);
        Assert.Equal("STMT-001", savedStatements[0].ExternalStatementId);
        Assert.Equal("Rahkaran", savedStatements[0].SourceSystem);
        Assert.False(savedStatements[0].HasDiscrepancy);

        // 2. Second sync with updated amount for the same statement ID
        client.StatementsToReturn[0].ApprovedAmount = 1_200_000_000m;
        client.StatementsToReturn[0].RetentionDeductionAmount = 120_000_000m; // 10% of 1.2B
        client.StatementsToReturn[0].VatAmount = 120_000_000m;                // 10% of 1.2B
        client.StatementsToReturn[0].EmployerInsuranceWithheldAmount = 60_000_000m; // 5% of 1.2B

        var secondSync = await syncService.SyncContractStatementsAsync(contract.Id);

        Assert.True(secondSync.Success);
        Assert.Equal(0, secondSync.InsertedCount);
        Assert.Equal(1, secondSync.UpdatedCount); // Updated existing record!

        var statementsAfterSecondSync = await context.ContractProgressStatements.Where(s => s.ConstructionContractId == contract.Id).ToListAsync();
        Assert.Single(statementsAfterSecondSync); // No duplicate created!
        Assert.Equal(1_200_000_000m, statementsAfterSecondSync[0].ApprovedAmount);
        Assert.Equal(120_000_000m, statementsAfterSecondSync[0].RetentionDeductionAmount);
    }

    // ── Test 2: Automated deduction reconciliation detects variances > 1,000 Rials
    [Fact]
    public void ReconcileStatement_AccuratelyDetectsVariance_AndPopulatesPersianNotes()
    {
        using var context = CreateContractingContext(nameof(ReconcileStatement_AccuratelyDetectsVariance_AndPopulatesPersianNotes));
        var client = new TestRahkaranClient();
        var options = new OptionsMonitorTest<RahkaranOptions>(new RahkaranOptions { RoundingTolerance = 1000m });
        var syncService = new RahkaranProgressStatementSyncService(context, client, options, NullLogger<RahkaranProgressStatementSyncService>.Instance);

        var contract = new ConstructionContract
        {
            InitialContractAmount = 10_000_000_000m,
            GoodPerformanceRetentionRate = 10.0m, // Expected = 10%
            VatRate = 10.0m,                      // Expected = 10%
            EmployerInsuranceRate = 5.0m          // Expected = 5%
        };

        // Statement with discrepancies:
        // ApprovedAmount = 1,000,000,000
        // Expected Retention = 100,000,000 -> Actual = 95,000,000 (diff = 5,000,000)
        // Expected VAT = 100,000,000 -> Actual = 80,000,000 (diff = 20,000,000)
        // Expected Insurance = 50,000,000 -> Actual = 40,000,000 (diff = 10,000,000)
        var statementWithDiscrepancy = new ContractProgressStatement
        {
            ApprovedAmount = 1_000_000_000m,
            RetentionDeductionAmount = 95_000_000m,
            VatAmount = 80_000_000m,
            EmployerInsuranceWithheldAmount = 40_000_000m
        };

        syncService.ReconcileStatement(statementWithDiscrepancy, contract, 1000m);

        Assert.True(statementWithDiscrepancy.HasDiscrepancy);
        Assert.NotNull(statementWithDiscrepancy.DiscrepancyNotes);
        Assert.Contains("مغایرت در کسر سپرده حسن انجام کار", statementWithDiscrepancy.DiscrepancyNotes);
        Assert.Contains("مغایرت در ارزش افزوده", statementWithDiscrepancy.DiscrepancyNotes);
        Assert.Contains("مغایرت در سپرده بیمه نزد کارفرما", statementWithDiscrepancy.DiscrepancyNotes);
        Assert.Contains("5,000,000", statementWithDiscrepancy.DiscrepancyNotes);
        Assert.Contains("20,000,000", statementWithDiscrepancy.DiscrepancyNotes);
        Assert.Contains("10,000,000", statementWithDiscrepancy.DiscrepancyNotes);

        // Statement with exact numbers (no discrepancy)
        var exactStatement = new ContractProgressStatement
        {
            ApprovedAmount = 1_000_000_000m,
            RetentionDeductionAmount = 100_000_000m,
            VatAmount = 100_000_000m,
            EmployerInsuranceWithheldAmount = 50_000_000m
        };

        syncService.ReconcileStatement(exactStatement, contract, 1000m);

        Assert.False(exactStatement.HasDiscrepancy);
        Assert.Null(exactStatement.DiscrepancyNotes);
    }

    // ── Test 3: Manual Statement fallback with immediate reconciliation ─────────
    [Fact]
    public async Task ManualProgressStatement_SavesAndAuditsDeductions()
    {
        using var context = CreateContractingContext(nameof(ManualProgressStatement_SavesAndAuditsDeductions));
        var client = new TestRahkaranClient();
        var options = new OptionsMonitorTest<RahkaranOptions>(new RahkaranOptions { RoundingTolerance = 1000m });
        var syncService = new RahkaranProgressStatementSyncService(context, client, options, NullLogger<RahkaranProgressStatementSyncService>.Instance);
        var calcService = new ContractingCalculationService(context);
        var creditQueryService = new ContractInsuranceCreditQueryService(context);
        var creditService = new ContractInsuranceCreditService(context, creditQueryService);
        var contractingService = new ContractingService(context, calcService, creditService, syncService);

        var contract = await contractingService.CreateContractAsync(new CreateContractDto
        {
            ContractNumber = "CNT-MAN-001",
            Title = "پروژه پل روگذر",
            ProjectName = "پل روگذر تقاطع",
            EmployerName = "شهرداری",
            WorkshopCode = "5544332211",
            ContractRowCode = "002",
            InitialContractAmount = 5_000_000_000m
        });

        // Create manual statement with exact figures
        var manualStatement = await contractingService.CreateManualProgressStatementAsync(new CreateProgressStatementDto
        {
            ConstructionContractId = contract.Id,
            StatementNumber = "1",
            StatementType = "موقت",
            StatementDate = DateTime.UtcNow,
            ApprovedAmount = 500_000_000m,
            RetentionDeductionAmount = 50_000_000m,       // 10%
            VatAmount = 50_000_000m,                      // 10%
            EmployerInsuranceWithheldAmount = 25_000_000m // 5%
        });

        Assert.Equal("Manual", manualStatement.SourceSystem);
        Assert.False(manualStatement.HasDiscrepancy);

        // Update manual statement with mismatch in retention
        var updatedStatement = await contractingService.UpdateProgressStatementAsync(new UpdateProgressStatementDto
        {
            Id = manualStatement.Id,
            StatementNumber = "1",
            StatementType = "موقت",
            StatementDate = DateTime.UtcNow,
            ApprovedAmount = 500_000_000m,
            RetentionDeductionAmount = 40_000_000m,       // Mismatch: expected 50M, actual 40M
            VatAmount = 50_000_000m,
            EmployerInsuranceWithheldAmount = 25_000_000m
        });

        Assert.True(updatedStatement.HasDiscrepancy);
        Assert.NotNull(updatedStatement.DiscrepancyNotes);
        Assert.Contains("مغایرت در کسر سپرده حسن انجام کار", updatedStatement.DiscrepancyNotes);
    }

    // ── Test 4: Graceful error handling when Rahkaran DB is unreachable ──────────
    [Fact]
    public async Task SyncContractStatements_GracefullyHandlesDatabaseUnreachability()
    {
        using var context = CreateContractingContext(nameof(SyncContractStatements_GracefullyHandlesDatabaseUnreachability));
        var client = new TestRahkaranClient { ThrowException = true };
        var options = new OptionsMonitorTest<RahkaranOptions>(new RahkaranOptions { RoundingTolerance = 1000m });
        var syncService = new RahkaranProgressStatementSyncService(context, client, options, NullLogger<RahkaranProgressStatementSyncService>.Instance);

        var contract = new ConstructionContract
        {
            ContractNumber = "CNT-OFFLINE-001",
            Title = "پروژه تست قطعی ارتباط",
            ProjectName = "پروژه آفلاین",
            EmployerName = "کارفرما تست",
            WorkshopCode = "9988776655",
            ContractRowCode = "003",
            RahkaranDetailCode = "DL-OFFLINE"
        };
        context.ConstructionContracts.Add(contract);
        await context.SaveChangesAsync();

        var result = await syncService.SyncContractStatementsAsync(contract.Id);

        Assert.False(result.Success);
        Assert.NotNull(result.ErrorMessage);
        Assert.Contains("خطا در برقراری ارتباط با پایگاه داده راهکاران", result.ErrorMessage);
    }

    // ── Test 5: Batch sync all active contracts telemetry ───────────────────────
    [Fact]
    public async Task SyncAllActiveContracts_AggregatesBatchTelemetry()
    {
        using var context = CreateContractingContext(nameof(SyncAllActiveContracts_AggregatesBatchTelemetry));
        var client = new TestRahkaranClient();
        var options = new OptionsMonitorTest<RahkaranOptions>(new RahkaranOptions { RoundingTolerance = 1000m });
        var syncService = new RahkaranProgressStatementSyncService(context, client, options, NullLogger<RahkaranProgressStatementSyncService>.Instance);

        // Active contract with Rahkaran codes
        context.ConstructionContracts.Add(new ConstructionContract
        {
            ContractNumber = "CNT-BATCH-1",
            Title = "قرارداد فعال ۱",
            ProjectName = "پروژه ۱",
            EmployerName = "کارفرما ۱",
            WorkshopCode = "1111111111",
            ContractRowCode = "001",
            RahkaranDetailCode = "DL-01",
            Status = ContractingProjectStatus.Active
        });

        // Closed contract (should be skipped in batch sync)
        context.ConstructionContracts.Add(new ConstructionContract
        {
            ContractNumber = "CNT-BATCH-2",
            Title = "قرارداد خاتمه‌یافته",
            ProjectName = "پروژه ۲",
            EmployerName = "کارفرما ۲",
            WorkshopCode = "2222222222",
            ContractRowCode = "002",
            RahkaranDetailCode = "DL-02",
            Status = ContractingProjectStatus.Closed
        });

        await context.SaveChangesAsync();

        client.StatementsToReturn =
        [
            new RahkaranStatementRowDto
            {
                ExternalStatementId = "STMT-B1",
                StatementNumber = "1",
                ApprovedAmount = 100_000_000m,
                RetentionDeductionAmount = 10_000_000m,
                VatAmount = 10_000_000m,
                EmployerInsuranceWithheldAmount = 5_000_000m
            }
        ];

        var batchResult = await syncService.SyncAllActiveContractsAsync();

        Assert.True(batchResult.Success);
        Assert.Equal(1, batchResult.TotalContractsProcessed); // Only the active contract
        Assert.Equal(1, batchResult.TotalInsertedCount);
    }

    // Simple test stub for IOptionsMonitor
    private class OptionsMonitorTest<T> : IOptionsMonitor<T> where T : class
    {
        public OptionsMonitorTest(T value) => CurrentValue = value;
        public T CurrentValue { get; }
        public T Get(string? name) => CurrentValue;
        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }
}
