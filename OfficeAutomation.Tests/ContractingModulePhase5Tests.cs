using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OfficeAutomation.Controllers;
using OfficeAutomation.Models;
using OfficeAutomation.Modules.Contracting.Application.DTOs;
using OfficeAutomation.Modules.Contracting.Application.Services;
using OfficeAutomation.Modules.Contracting.Domain.Entities;
using OfficeAutomation.Modules.Contracting.Domain.Enums;
using OfficeAutomation.Modules.Contracting.Infrastructure.Persistence;
using OfficeAutomation.Modules.Contracting.Infrastructure.Rahkaran;
using OfficeAutomation.Modules.Contracting.Infrastructure.Sms;
using OfficeAutomation.Modules.Platform.Infrastructure.Persistence;
using OfficeAutomation.Modules.Office.Infrastructure.Persistence;
using OfficeAutomation.Services;
using Xunit;

namespace OfficeAutomation.Tests;

public sealed class ContractingModulePhase5Tests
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

    private class TestRahkaranClient : IRahkaranClient
    {
        public Task<List<RahkaranStatementRowDto>> FetchStatementsAsync(string? dlCode, string? contractCode, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new List<RahkaranStatementRowDto>());
        }

        public Task<(bool Success, string Message, int SampleCount)> TestConnectionAsync(string? connectionStringOverride, string? queryTemplateOverride, CancellationToken cancellationToken = default)
        {
            return Task.FromResult((true, "تست اتصال موفقیت‌آمیز بود.", 0));
        }
    }

    private class FakeWebHostEnvironment : IWebHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "OfficeAutomation";
        public string WebRootPath { get; set; } = Path.Combine(Path.GetTempPath(), "rhyno_webroot_" + Guid.NewGuid().ToString("N"));
        public Microsoft.Extensions.FileProviders.IFileProvider WebRootFileProvider { get; set; } = null!;
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }

    private class FakeAuthorizationService : IAuthorizationService
    {
        public bool Succeeded { get; set; } = true;

        public Task<AuthorizationResult> AuthorizeAsync(ClaimsPrincipal user, object? resource, IEnumerable<IAuthorizationRequirement> requirements)
        {
            return Task.FromResult(Succeeded ? AuthorizationResult.Success() : AuthorizationResult.Failed());
        }

        public Task<AuthorizationResult> AuthorizeAsync(ClaimsPrincipal user, object? resource, string policyName)
        {
            return Task.FromResult(Succeeded ? AuthorizationResult.Success() : AuthorizationResult.Failed());
        }
    }

    // ── بخش اول: آزمون‌های ابزار تاریخ و ارقام فارسی (ContractingDateHelper) ───────────

    [Fact]
    public void ParseJalaliDate_WithVariousFormatsAndDigits_ParsesCorrectly()
    {
        // 1405/08/25 = 2026-11-16 (Utc)
        var latinSlash = ContractingDateHelper.ParseJalaliDate("1405/08/25");
        Assert.NotNull(latinSlash);
        Assert.Equal(2026, latinSlash!.Value.Year);
        Assert.Equal(11, latinSlash.Value.Month);
        Assert.Equal(16, latinSlash.Value.Day);
        Assert.Equal(DateTimeKind.Utc, latinSlash.Value.Kind);

        // Persian digits: ۱۴۰۵/۰۸/۲۵
        var persianSlash = ContractingDateHelper.ParseJalaliDate("۱۴۰۵/۰۸/۲۵");
        Assert.NotNull(persianSlash);
        Assert.Equal(latinSlash.Value, persianSlash!.Value);

        // Arabic-Indic digits: ١٤٠٥/٠٨/٢٥
        var arabicSlash = ContractingDateHelper.ParseJalaliDate("١٤٠٥/٠٨/٢٥");
        Assert.NotNull(arabicSlash);
        Assert.Equal(latinSlash.Value, arabicSlash!.Value);

        // Dashes: 1405-08-25
        var withDashes = ContractingDateHelper.ParseJalaliDate("1405-08-25");
        Assert.NotNull(withDashes);
        Assert.Equal(latinSlash.Value, withDashes!.Value);
    }

    [Fact]
    public void IsValidJalaliDate_LeapYearHandling_IdentifiesCorrectly()
    {
        // 1403 is a leap year (Esfand has 30 days)
        Assert.True(ContractingDateHelper.IsValidJalaliDate(1403, 12, 30));

        // 1402 is NOT a leap year (Esfand has 29 days)
        Assert.False(ContractingDateHelper.IsValidJalaliDate(1402, 12, 30));
        Assert.True(ContractingDateHelper.IsValidJalaliDate(1402, 12, 29));

        // Month 1-6 has 31 days
        Assert.True(ContractingDateHelper.IsValidJalaliDate(1403, 6, 31));

        // Month 7-11 has 30 days
        Assert.False(ContractingDateHelper.IsValidJalaliDate(1403, 7, 31));
        Assert.True(ContractingDateHelper.IsValidJalaliDate(1403, 7, 30));
    }

    [Fact]
    public void ToJalaliString_AndPersianFormatting_WorksCleanly()
    {
        var dt = new DateTime(2026, 11, 16, 0, 0, 0, DateTimeKind.Utc);
        var str = ContractingDateHelper.ToJalaliString(dt);
        Assert.Equal("1405/08/25", str);

        var persianStr = ContractingDateHelper.ToJalaliStringPersian(dt);
        Assert.Equal("۱۴۰۵/۰۸/۲۵", persianStr);

        var rialStr = ContractingDateHelper.FormatRial(1234567890m);
        Assert.Contains("1,234,567,890", rialStr);
        Assert.Contains("ریال", rialStr);

        var percentStr = ContractingDateHelper.FormatPercent(6.6m);
        Assert.Equal("6.6٪", percentStr);
    }

    // ── بخش دوم: آزمون‌های کنترلر و نقاط انتهایی (ContractingController) ─────────────

    [Fact]
    public void CalculatePreview_ReturnsCorrectServerSideCalculation()
    {
        var dbName = Guid.NewGuid().ToString();
        var context = CreateContractingContext(dbName);
        var calcService = new ContractingCalculationService(context);
        var controller = CreateTestController(contractingContext: context, calcService: calcService);

        var request = new CalculatePreviewRequest
        {
            EffectiveAmount = 10_000_000_000m,
            ContractorInsRate = 1.6m,
            EmployerInsRate = 5.0m,
            RetentionRate = 10.0m,
            VatRate = 10.0m
        };

        var actionResult = controller.CalculatePreview(request);
        var jsonResult = Assert.IsType<JsonResult>(actionResult);

        dynamic data = jsonResult.Value!;
        Assert.True((bool)data.success);

        var calcDto = (ContractCalculationResultDto)data.data;
        Assert.Equal(160_000_000m, calcDto.ContractorInsuranceAmount);
        Assert.Equal(500_000_000m, calcDto.EmployerInsuranceAmount);
        Assert.Equal(660_000_000m, calcDto.TotalInsuranceCeilingAmount);
        Assert.Equal(1_000_000_000m, calcDto.GoodPerformanceRetentionAmount);
        Assert.Equal(1_000_000_000m, calcDto.VatAmount);
    }

    [Fact]
    public async Task CreditSummary_ReturnsFullDto()
    {
        var dbName = Guid.NewGuid().ToString();
        var contractingContext = CreateContractingContext(dbName);
        var calcService = new ContractingCalculationService(contractingContext);
        var creditQueryService = new ContractInsuranceCreditQueryService(contractingContext);
        var creditService = new ContractInsuranceCreditService(contractingContext, creditQueryService);

        var contract = new ConstructionContract
        {
            ContractNumber = "PRJ-901",
            Title = "پروژه بیمارستان",
            ProjectName = "بیمارستان",
            EmployerName = "دانشگاه علوم پزشکی",
            WorkshopCode = "12345",
            ContractRowCode = "01",
            InitialContractAmount = 10_000_000_000m,
            EffectiveContractAmount = 10_000_000_000m,
            TotalInsuranceCeilingAmount = 660_000_000m
        };
        contractingContext.ConstructionContracts.Add(contract);
        await contractingContext.SaveChangesAsync();

        var controller = CreateTestController(contractingContext: contractingContext, creditService: creditService, calcService: calcService);

        var actionResult = await controller.CreditSummary(contract.Id, CancellationToken.None);
        var jsonResult = Assert.IsType<JsonResult>(actionResult);

        dynamic val = jsonResult.Value!;
        Assert.True((bool)val.success);
        var summary = (ContractInsuranceCreditSummaryDto)val.data;
        Assert.Equal(660_000_000m, summary.TotalInsuranceCeiling);
    }

    [Fact]
    public async Task InsurancePreview_ChecksOverrunAccurately()
    {
        var dbName = Guid.NewGuid().ToString();
        var contractingContext = CreateContractingContext(dbName);
        var calcService = new ContractingCalculationService(contractingContext);
        var creditQueryService = new ContractInsuranceCreditQueryService(contractingContext);
        var creditService = new ContractInsuranceCreditService(contractingContext, creditQueryService);

        var contract = new ConstructionContract
        {
            ContractNumber = "PRJ-902",
            Title = "پروژه اداری",
            ProjectName = "برج اداری",
            EmployerName = "شرکت توسعه",
            WorkshopCode = "54321",
            ContractRowCode = "02",
            InitialContractAmount = 10_000_000_000m,
            EffectiveContractAmount = 10_000_000_000m,
            TotalInsuranceCeilingAmount = 660_000_000m
        };
        contractingContext.ConstructionContracts.Add(contract);
        await contractingContext.SaveChangesAsync();

        var controller = CreateTestController(contractingContext: contractingContext, creditService: creditService, calcService: calcService);

        // پیشنهاد مصرف ۷۰۰ میلیون (سقف ۶۶۰ میلیون است)
        var previewReq = new InsurancePreviewRequest
        {
            ContractId = contract.Id,
            ProposedAmount = 700_000_000m
        };

        var actionResult = await controller.InsurancePreview(previewReq, CancellationToken.None);
        var jsonResult = Assert.IsType<JsonResult>(actionResult);

        dynamic val = jsonResult.Value!;
        Assert.True((bool)val.success);
        var previewDto = (InsuranceEntryValidationResultDto)val.data;
        Assert.True(previewDto.WillExceedCeiling);
        Assert.Equal(40_000_000m, previewDto.ExceedAmount);
        Assert.Contains("۶.۶٪", previewDto.WarningMessage);
    }

    [Fact]
    public async Task SaveInsuranceEntry_RejectsUnauthorizedOverrun()
    {
        var dbName = Guid.NewGuid().ToString();
        var contractingContext = CreateContractingContext(dbName);
        var calcService = new ContractingCalculationService(contractingContext);
        var creditQueryService = new ContractInsuranceCreditQueryService(contractingContext);
        var creditService = new ContractInsuranceCreditService(contractingContext, creditQueryService);

        var contract = new ConstructionContract
        {
            ContractNumber = "PRJ-903",
            Title = "پروژه صنعتی",
            ProjectName = "سوله صنعتی",
            EmployerName = "شرکت شهرکها",
            WorkshopCode = "99887",
            ContractRowCode = "03",
            InitialContractAmount = 10_000_000_000m,
            EffectiveContractAmount = 10_000_000_000m,
            TotalInsuranceCeilingAmount = 660_000_000m
        };
        contractingContext.ConstructionContracts.Add(contract);
        await contractingContext.SaveChangesAsync();

        // کاربر عادی بدون مجوز تایید مازاد سقف (Contracting.ApproveOverrun)
        var fakeAuth = new FakeAuthorizationService { Succeeded = false };
        var controller = CreateTestController(contractingContext: contractingContext, creditService: creditService, calcService: calcService, authService: fakeAuth);

        // تلاش برای ثبت ردیف ۸۰۰ میلیون تومانی بدون تایید
        var dto = new SaveInsuranceEntryDto
        {
            ConstructionContractId = contract.Id,
            JalaliYear = 1403,
            JalaliMonth = 5,
            PeriodLabel = "مرداد ۱۴۰۳",
            DeclaredInsuranceAmount = 800_000_000m,
            IsOverrunAcknowledged = false
        };

        var result = await controller.SaveInsuranceEntry(dto, receiptFile: null, CancellationToken.None);
        var jsonResult = Assert.IsType<JsonResult>(result);

        dynamic val = jsonResult.Value!;
        Assert.False((bool)val.success);
        Assert.True((bool)val.requiresAcknowledgment);
        Assert.False((bool)val.canAcknowledge);
    }

    [Fact]
    public async Task UsersLookup_FiltersActiveUsersByPersianTerm()
    {
        var dbName = Guid.NewGuid().ToString();
        var officeContext = CreateOfficeContext(dbName);

        var dept = new Department { Name = "فنی و مهندسی" };
        officeContext.Departments.Add(dept);
        await officeContext.SaveChangesAsync();

        officeContext.Users.AddRange(
            new User { Id = "u1", FullName = "سهراب سپهری", UserName = "sohrab", DepartmentId = dept.Id, PhoneNumber = "09121111111" },
            new User { Id = "u2", FullName = "محمدرضا شفیعی", UserName = "shafiei", DepartmentId = dept.Id, PhoneNumber = "09122222222" },
            new User { Id = "u3", FullName = "علی اسفندیاری", UserName = "nima", PhoneNumber = "09123333333" }
        );
        await officeContext.SaveChangesAsync();

        var controller = CreateTestController(officeContext: officeContext);

        var actionResult = await controller.UsersLookup("سهراب", CancellationToken.None);
        var jsonResult = Assert.IsType<JsonResult>(actionResult);

        dynamic val = jsonResult.Value!;
        Assert.True((bool)val.success);
        var list = (List<ContractingUserLookupDto>)val.data;
        Assert.Single(list);
        Assert.Equal("سهراب سپهری", list[0].FullName);
        Assert.Equal("فنی و مهندسی", list[0].Department);
    }

    [Fact]
    public async Task Clauses_ImportStandardTemplate_ImportsFullArticles()
    {
        var dbName = Guid.NewGuid().ToString();
        var contractingContext = CreateContractingContext(dbName);
        var calcService = new ContractingCalculationService(contractingContext);
        var creditQueryService = new ContractInsuranceCreditQueryService(contractingContext);
        var creditService = new ContractInsuranceCreditService(contractingContext, creditQueryService);
        var contractingService = new ContractingService(contractingContext, calcService, creditService);

        var contract = new ConstructionContract
        {
            ContractNumber = "PRJ-904",
            Title = "پروژه عمرانی نشریه ۴۳۱۱",
            ProjectName = "پل بزرگ",
            EmployerName = "راه و شهرسازی",
            WorkshopCode = "11223",
            ContractRowCode = "04",
            InitialContractAmount = 5_000_000_000m,
            EffectiveContractAmount = 5_000_000_000m
        };
        contractingContext.ConstructionContracts.Add(contract);
        await contractingContext.SaveChangesAsync();

        var controller = CreateTestController(contractingContext: contractingContext, contractingService: contractingService);

        var actionResult = await controller.ImportStandardTemplate(contract.Id, CancellationToken.None);
        var jsonResult = Assert.IsType<JsonResult>(actionResult);

        dynamic val = jsonResult.Value!;
        Assert.True((bool)val.success);
        Assert.Equal(18, (int)val.importedCount);

        var savedClauses = await contractingContext.ConstructionContractClauses.Where(c => c.ConstructionContractId == contract.Id).ToListAsync();
        Assert.Equal(18, savedClauses.Count);
        Assert.Contains(savedClauses, c => c.ClauseNumber.Contains("۳۸")); // ماده ۳۸ تأمین اجتماعی
    }

    [Fact]
    public async Task TriggerAlertsNow_EvaluatesAndReturnsTelemetry()
    {
        var dbName = Guid.NewGuid().ToString();
        var contractingContext = CreateContractingContext(dbName);

        var contract = new ConstructionContract
        {
            ContractNumber = "PRJ-905",
            Title = "پروژه تست هشدار فوری",
            ProjectName = "مجتمع تجاری",
            EmployerName = "سازمان بازرگانی",
            WorkshopCode = "44556",
            ContractRowCode = "05",
            InitialContractAmount = 10_000_000_000m,
            EffectiveContractAmount = 10_000_000_000m,
            TotalInsuranceCeilingAmount = 660_000_000m
        };
        contractingContext.ConstructionContracts.Add(contract);
        await contractingContext.SaveChangesAsync();

        var controller = CreateTestController(contractingContext: contractingContext);

        var actionResult = await controller.TriggerAlertsNow(contract.Id, CancellationToken.None);
        var jsonResult = Assert.IsType<JsonResult>(actionResult);

        dynamic val = jsonResult.Value!;
        Assert.True((bool)val.success);
        var evalResult = (ContractAlertEvaluationResultDto)val.data;
        Assert.Equal(contract.Id, evalResult.ContractId);
    }

    // ── هلپر کمکی ایجاد نمونه آزمایشی ContractingController ────────────────────────

    private static ContractingController CreateTestController(
        ContractingDbContext? contractingContext = null,
        OfficeDbContext? officeContext = null,
        IContractingService? contractingService = null,
        IContractingCalculationService? calcService = null,
        IContractInsuranceCreditService? creditService = null,
        IRahkaranProgressStatementSyncService? syncService = null,
        IContractingAlertEvaluatorService? alertEvaluatorService = null,
        IContractingSmsSender? smsSender = null,
        IAuthorizationService? authService = null)
    {
        var dbName = Guid.NewGuid().ToString();
        contractingContext ??= CreateContractingContext(dbName);
        officeContext ??= CreateOfficeContext(dbName);

        calcService ??= new ContractingCalculationService(contractingContext);
        var creditQueryService = new ContractInsuranceCreditQueryService(contractingContext);
        creditService ??= new ContractInsuranceCreditService(contractingContext, creditQueryService);
        smsSender ??= new ConfigurableSmsSender(
            new TestHttpClientFactory(),
            new OptionsMonitorTest<ContractingSmsOptions>(new ContractingSmsOptions { Provider = "Mock" }),
            NullLogger<ConfigurableSmsSender>.Instance);

        var msgBuilder = new ContractingAlertMessageBuilder();
        var notificationService = new NotificationService(officeContext);
        alertEvaluatorService ??= new ContractingAlertEvaluatorService(
            contractingContext,
            creditQueryService,
            msgBuilder,
            smsSender,
            NullLogger<ContractingAlertEvaluatorService>.Instance,
            notificationService,
            hubContext: null);

        var syncOptions = new OptionsMonitorTest<RahkaranOptions>(new RahkaranOptions { RoundingTolerance = 1000m });
        syncService ??= new RahkaranProgressStatementSyncService(
            contractingContext,
            new TestRahkaranClient(),
            syncOptions,
            NullLogger<RahkaranProgressStatementSyncService>.Instance);

        contractingService ??= new ContractingService(contractingContext, calcService, creditService, syncService, alertEvaluatorService);

        var excelExportService = new ContractingExcelExportService(contractingService, creditService);
        var rahkaranClient = new TestRahkaranClient();
        var platformOptions = new DbContextOptionsBuilder<PlatformDbContext>().UseInMemoryDatabase("Platform_" + Guid.NewGuid()).Options;
        var platformContext = new PlatformDbContext(platformOptions);
        var rahkaranOptions = new OptionsMonitorTest<RahkaranOptions>(new RahkaranOptions());

        authService ??= new FakeAuthorizationService { Succeeded = true };
        var env = new FakeWebHostEnvironment();
        var smsOptions = new OptionsMonitorTest<ContractingSmsOptions>(new ContractingSmsOptions { Provider = "Mock" });
        var logger = new NullLogger<ContractingController>();

        var controller = new ContractingController(
            contractingService,
            calcService,
            creditService,
            syncService,
            alertEvaluatorService,
            smsSender,
            excelExportService,
            rahkaranClient,
            contractingContext,
            officeContext,
            platformContext,
            authService,
            env,
            smsOptions,
            rahkaranOptions,
            logger);

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "test-user-id"),
            new Claim(ClaimTypes.Name, "testuser")
        };
        var identity = new ClaimsIdentity(claims, "TestAuth");
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(identity)
            }
        };

        return controller;
    }
}
