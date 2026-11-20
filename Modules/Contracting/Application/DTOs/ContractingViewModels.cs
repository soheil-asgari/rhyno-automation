using OfficeAutomation.Modules.Contracting.Domain.Entities;
using OfficeAutomation.Modules.Contracting.Domain.Enums;

namespace OfficeAutomation.Modules.Contracting.Application.DTOs;

/// <summary>
/// مدل نمایش صفحه اصلی و داشبورد اجرایی پیمانکاری
/// </summary>
public class ContractingIndexViewModel
{
    public ContractingDashboardSummaryDto DashboardSummary { get; set; } = new();
    public List<ContractListItemDto> Contracts { get; set; } = [];
    public ContractFilterDto Filter { get; set; } = new();
    public List<string> EmployerNames { get; set; } = [];
}

/// <summary>
/// مدل جامع نمایش تب‌بندی ۷ گانه کاک‌پیت پیمان
/// </summary>
public class ContractCockpitViewModel
{
    public ContractDetailDto Contract { get; set; } = new();
    public ContractInsuranceCreditSummaryDto InsuranceCreditSummary { get; set; } = new();
    public List<ContractInsuranceEntry> InsuranceEntries { get; set; } = [];
    public List<ContractClauseDto> Clauses { get; set; } = [];
    public List<ContractAmendmentDto> Amendments { get; set; } = [];
    public List<ContractGuaranteeDto> Guarantees { get; set; } = [];
    public List<ContractProgressStatementDto> ProgressStatements { get; set; } = [];
    public List<ContractAlertSubscriptionDto> AlertSubscriptions { get; set; } = [];
    public List<ContractAlertLogDto> AlertLogs { get; set; } = [];
    public string ActiveTab { get; set; } = "overview";
}

/// <summary>
/// درخواست محاسبه زنده فیلدهای مالی پیمان
/// </summary>
public class CalculatePreviewRequest
{
    public decimal EffectiveAmount { get; set; }
    public decimal ContractorInsRate { get; set; } = 1.6m;
    public decimal EmployerInsRate { get; set; } = 5.0m;
    public decimal RetentionRate { get; set; } = 10.0m;
    public decimal VatRate { get; set; } = 10.0m;
}

/// <summary>
/// درخواست ارزیابی پیش از ذخیره ردیف بیمه ماهانه
/// </summary>
public class InsurancePreviewRequest
{
    public int ContractId { get; set; }
    public decimal ProposedAmount { get; set; }
    public int? ExcludeEntryId { get; set; }
}

/// <summary>
/// داده کاربر برای سلکتور مخاطبان هشدارهای پیمان
/// </summary>
public class ContractingUserLookupDto
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string? Department { get; set; }
}

/// <summary>
/// درخواست ارسال پیامک آزمایشی
/// </summary>
public class SendTestSmsRequest
{
    public string MobileNumber { get; set; } = string.Empty;
    public string? Message { get; set; }
}

/// <summary>
/// مدل تنظیمات سراسری پیامک، آستانه‌های هشدار و نگاشت SQL راهکاران
/// </summary>
public class ContractingAlertSettingsViewModel
{
    // تنظیمات پیامک (SMS)
    public string Provider { get; set; } = "Mock";
    public string? ApiKey { get; set; }
    public string? SenderNumber { get; set; }
    public string? EndpointUrl { get; set; }
    public string DefaultRialThresholdsCsv { get; set; } = "75,85,90,95,100";
    public string DefaultDaysThresholdsCsv { get; set; } = "30,15,10,5,1,0";
    public bool EnableDailyJob { get; set; } = true;
    public int DailyAlertRunHour { get; set; } = 8;
    public string? StatusMessage { get; set; }
    public bool IsSuccess { get; set; }

    // تنظیمات یکپارچه‌سازی و اتصال راهکاران (Rahkaran SQL Integration)
    public string? RahkaranConnectionString { get; set; }
    public decimal RahkaranRoundingTolerance { get; set; } = 1000m;
    public string? RahkaranQueryTemplate { get; set; }
}

/// <summary>
/// درخواست ارزیابی و تست اتصال پایگاه داده راهکاران
/// </summary>
public class TestRahkaranQueryRequest
{
    public string? ConnectionString { get; set; }
    public string? QueryTemplate { get; set; }
}
