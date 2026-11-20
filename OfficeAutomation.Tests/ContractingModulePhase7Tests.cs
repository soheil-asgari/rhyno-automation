using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using OfficeAutomation.Modules.Contracting.Application.DTOs;
using OfficeAutomation.Modules.Contracting.Application.Services;
using OfficeAutomation.Modules.Contracting.Domain.Entities;
using OfficeAutomation.Modules.Contracting.Domain.Enums;
using OfficeAutomation.Modules.Contracting.Infrastructure.Persistence;
using Xunit;

namespace OfficeAutomation.Tests;

public class ContractingModulePhase7Tests
{
    private static ContractingDbContext CreateContext(string dbName)
    {
        var options = new DbContextOptionsBuilder<ContractingDbContext>()
            .UseInMemoryDatabase(databaseName: dbName)
            .EnableSensitiveDataLogging()
            .Options;

        return new ContractingDbContext(options);
    }

    [Fact]
    public async Task ExportInsuranceCardexAsync_GeneratesValidRtlPersianExcelWorkbookWith3Sheets()
    {
        // Arrange
        var dbName = nameof(ExportInsuranceCardexAsync_GeneratesValidRtlPersianExcelWorkbookWith3Sheets);
        using var context = CreateContext(dbName);

        var contract = new ConstructionContract
        {
            ContractNumber = "CNT-EXCEL-001",
            Title = "پروژه احداث تصفیه‌خانه مرکزی",
            ProjectName = "تصفیه‌خانه مرکزی صنعتی",
            EmployerName = "شرکت ملی صنایع پتروشیمی",
            WorkshopCode = "9876543210",
            ContractRowCode = "01",
            InitialContractAmount = 10_000_000_000m,
            EffectiveContractAmount = 10_000_000_000m,
            ContractorInsuranceRate = 1.6m,
            EmployerInsuranceRate = 5.0m,
            TotalInsuranceRate = 6.6m,
            TotalInsuranceCeilingAmount = 660_000_000m,
            ContractorInsuranceAmount = 160_000_000m,
            EmployerInsuranceAmount = 500_000_000m,
            GoodPerformanceRetentionRate = 10m,
            GoodPerformanceRetentionAmount = 1_000_000_000m,
            VatRate = 10m,
            VatAmount = 1_000_000_000m,
            AdvancePaymentRate = 20m,
            AdvancePaymentAmount = 2_000_000_000m,
            TotalAmountWithVat = 11_000_000_000m,
            LandHandoverDate = DateTime.UtcNow.AddMonths(-3),
            InitialEndDate = DateTime.UtcNow.AddMonths(9),
            EffectiveEndDate = DateTime.UtcNow.AddMonths(9),
            Status = ContractingProjectStatus.Active
        };
        context.ConstructionContracts.Add(contract);
        await context.SaveChangesAsync();

        // Add insurance list entry
        var entry = new ContractInsuranceEntry
        {
            ConstructionContractId = contract.Id,
            JalaliYear = 1404,
            JalaliMonth = 8,
            PeriodLabel = "1404/08",
            ListReceiptNumber = "REC-998811",
            InsuredPersonnelCount = 45,
            TotalInsurableWages = 1_200_000_000m,
            DeclaredInsuranceAmount = 79_200_000m,
            Status = InsuranceEntryStatus.Paid,
            PaidDate = DateTime.UtcNow.AddDays(-10)
        };
        context.ContractInsuranceEntries.Add(entry);

        // Add progress statement
        var statement = new ContractProgressStatement
        {
            ConstructionContractId = contract.Id,
            StatementNumber = "PV-01",
            ExternalStatementId = "RAH-PV-001",
            GrossCumulativeAmount = 2_000_000_000m,
            CurrentPeriodGrossAmount = 2_000_000_000m,
            ApprovedAmount = 1_800_000_000m,
            EmployerInsuranceWithheldAmount = 90_000_000m,
            RetentionDeductionAmount = 180_000_000m,
            VatAmount = 180_000_000m,
            NetPayableAmount = 1_710_000_000m,
            StatementType = "موقت",
            HasDiscrepancy = false,
            StatementDate = DateTime.UtcNow.AddDays(-20)
        };
        context.ContractProgressStatements.Add(statement);
        await context.SaveChangesAsync();

        var calcService = new ContractingCalculationService(context);
        var creditQueryService = new ContractInsuranceCreditQueryService(context);
        var creditService = new ContractInsuranceCreditService(context, creditQueryService);
        var contractingService = new ContractingService(context, calcService, creditService);
        var exportService = new ContractingExcelExportService(contractingService, creditService);

        // Act
        var fileBytes = await exportService.ExportInsuranceCardexAsync(contract.Id);

        // Assert
        Assert.NotNull(fileBytes);
        Assert.True(fileBytes.Length > 0);

        // Inspect Excel workbook contents using ClosedXML
        using var stream = new MemoryStream(fileBytes);
        using var workbook = new XLWorkbook(stream);

        Assert.Equal(3, workbook.Worksheets.Count);

        // Sheet 1: Contract Summary
        var ws1 = workbook.Worksheet(1);
        Assert.Equal("خلاصه پیمان و تفکیک مالی", ws1.Name);
        Assert.True(ws1.RightToLeft);
        Assert.Equal(contract.Title, ws1.Cell("C5").GetString());
        Assert.Equal(contract.ContractNumber, ws1.Cell("B6").GetString());
        Assert.Equal(contract.ProjectName, ws1.Cell("D6").GetString());
        Assert.Equal(contract.EmployerName, ws1.Cell("F6").GetString());
        Assert.Equal(10_000_000_000m, ws1.Cell("B16").GetValue<decimal>());

        // Sheet 2: Monthly Insurance Ledger
        var ws2 = workbook.Worksheet(2);
        Assert.Equal("کاردکس اعتبارات بیمه", ws2.Name);
        Assert.True(ws2.RightToLeft);
        Assert.Equal(1404, ws2.Cell("B5").GetValue<int>());
        Assert.Equal("آبان", ws2.Cell("C5").GetString());
        Assert.Equal("REC-998811", ws2.Cell("D5").GetString());
        Assert.Equal(45, ws2.Cell("E5").GetValue<int>());
        Assert.Equal(79_200_000m, ws2.Cell("G5").GetValue<decimal>());

        // Sheet 3: Rahkaran Progress Statements
        var ws3 = workbook.Worksheet(3);
        Assert.Equal("صورت‌وضعیت‌ها و مغایرت‌ها", ws3.Name);
        Assert.True(ws3.RightToLeft);
        Assert.Equal("PV-01", ws3.Cell("B5").GetString());
        Assert.Equal(1_800_000_000m, ws3.Cell("F5").GetValue<decimal>());
        Assert.Equal(90_000_000m, ws3.Cell("I5").GetValue<decimal>());
    }
}
