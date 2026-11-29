using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OfficeAutomation.Filters;
using OfficeAutomation.Models;
using OfficeAutomation.Modules.Contracting.Application.DTOs;
using OfficeAutomation.Modules.Contracting.Application.Services;
using OfficeAutomation.Modules.Contracting.Domain.Entities;
using OfficeAutomation.Modules.Contracting.Domain.Enums;
using OfficeAutomation.Modules.Contracting.Infrastructure.Persistence;
using OfficeAutomation.Modules.Contracting.Infrastructure.Rahkaran;
using OfficeAutomation.Modules.Contracting.Infrastructure.Sms;
using OfficeAutomation.Modules.Office.Infrastructure.Persistence;
using OfficeAutomation.Modules.Platform.Infrastructure.Persistence;
using OfficeAutomation.Services.Licensing;
using OfficeAutomation.Services.Security;
using OfficeAutomation.Utilities;

namespace OfficeAutomation.Controllers;

/// <summary>
/// کنترلر جامع ماژول پیمانکاری ساختمانی، کاک‌پیت ۷‌گانه پیمان، مدیریت اعتبار بیمه ماده ۳۸ و هشدارهای چندکاناله
/// </summary>
[Authorize]
[RequiresModule(LicensableModules.Contracts)]
[RequireAccessArea("Contracting")]
[PermissionAuthorize("Contracting.View")]
public class ContractingController : Controller
{
    private readonly IContractingService _contractingService;
    private readonly IContractingCalculationService _calculationService;
    private readonly IContractInsuranceCreditService _insuranceCreditService;
    private readonly IRahkaranProgressStatementSyncService _syncService;
    private readonly IContractingAlertEvaluatorService _alertEvaluatorService;
    private readonly IContractingSmsSender _smsSender;
    private readonly IContractingExcelExportService _excelExportService;
    private readonly IRahkaranClient _rahkaranClient;
    private readonly ContractingDbContext _contractingContext;
    private readonly OfficeDbContext _officeContext;
    private readonly PlatformDbContext _platformContext;
    private readonly IAuthorizationService _authorizationService;
    private readonly IWebHostEnvironment _env;
    private readonly IOptionsMonitor<ContractingSmsOptions> _smsOptionsMonitor;
    private readonly IOptionsMonitor<RahkaranOptions> _rahkaranOptionsMonitor;
    private readonly ILogger<ContractingController> _logger;

    public ContractingController(
        IContractingService contractingService,
        IContractingCalculationService calculationService,
        IContractInsuranceCreditService insuranceCreditService,
        IRahkaranProgressStatementSyncService syncService,
        IContractingAlertEvaluatorService alertEvaluatorService,
        IContractingSmsSender smsSender,
        IContractingExcelExportService excelExportService,
        IRahkaranClient rahkaranClient,
        ContractingDbContext contractingContext,
        OfficeDbContext officeContext,
        PlatformDbContext platformContext,
        IAuthorizationService authorizationService,
        IWebHostEnvironment env,
        IOptionsMonitor<ContractingSmsOptions> smsOptionsMonitor,
        IOptionsMonitor<RahkaranOptions> rahkaranOptionsMonitor,
        ILogger<ContractingController> logger)
    {
        _contractingService = contractingService;
        _calculationService = calculationService;
        _insuranceCreditService = insuranceCreditService;
        _syncService = syncService;
        _alertEvaluatorService = alertEvaluatorService;
        _smsSender = smsSender;
        _excelExportService = excelExportService;
        _rahkaranClient = rahkaranClient;
        _contractingContext = contractingContext;
        _officeContext = officeContext;
        _platformContext = platformContext;
        _authorizationService = authorizationService;
        _env = env;
        _smsOptionsMonitor = smsOptionsMonitor;
        _rahkaranOptionsMonitor = rahkaranOptionsMonitor;
        _logger = logger;
    }

    private string GetCurrentUserId()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!string.IsNullOrWhiteSpace(userId))
        {
            return userId;
        }

        return User.Identity?.Name ?? "system";
    }

    private async Task<bool> HasPermissionAsync(string permission)
    {
        if (User.IsInRole("Admin") || string.Equals(User.Identity?.Name, "admin", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var result = await _authorizationService.AuthorizeAsync(User, PermissionAuthorizationPolicyProvider.PolicyPrefix + permission);
        return result.Succeeded;
    }

    private async Task<string> SaveUploadedFileAsync(IFormFile file, string subFolder, CancellationToken ct)
    {
        if (file.Length <= 0)
        {
            throw new InvalidOperationException("فایل ارسالی خالی است.");
        }

        const long maxBytes = 15 * 1024 * 1024; // 15 MB
        if (file.Length > maxBytes)
        {
            throw new InvalidOperationException("حجم فایل بیشتر از حد مجاز (۱۵ مگابایت) است.");
        }

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        var allowedExtensions = new[] { ".pdf", ".jpg", ".jpeg", ".png" };
        if (!allowedExtensions.Contains(ext))
        {
            throw new InvalidOperationException("پسوند فایل مجاز نیست. تنها فایلهای PDF و تصویر (JPG, PNG) مجاز هستند.");
        }

        var webRoot = _env.WebRootPath;
        if (string.IsNullOrWhiteSpace(webRoot))
        {
            webRoot = Path.Combine(_env.ContentRootPath, "wwwroot");
        }

        var targetFolder = Path.Combine(webRoot, "uploads", "contracting", subFolder);
        Directory.CreateDirectory(targetFolder);

        var safeFileName = $"{Guid.NewGuid():N}_{Path.GetFileName(file.FileName)}";
        var fullPath = Path.Combine(targetFolder, safeFileName);

        await using var stream = new FileStream(fullPath, FileMode.Create);
        await file.CopyToAsync(stream, ct);

        return $"/uploads/contracting/{subFolder}/{safeFileName}";
    }

    // ══════════════════════════════════════════════════════════════════════════
    //  صفحات اصلی و ناوبری (Page Actions returning Views)
    // ══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// GET /Contracting (Index): داشبورد مدیریتی و گرید نظارت بر پروژه‌های پیمانکاری همراه با فیلترها
    /// </summary>
    [HttpGet]
    [Route("Contracting")]
    [Route("Contracting/Index")]
    [PermissionAuthorize("Contracting.View")]
    public async Task<IActionResult> Index([FromQuery] ContractFilterDto? filter, CancellationToken ct)
    {
        filter ??= new ContractFilterDto();
        var summary = await _contractingService.GetDashboardSummaryAsync(ct);
        var contracts = await _contractingService.GetContractsAsync(filter, ct);

        var employerNames = await _contractingContext.ConstructionContracts
            .AsNoTracking()
            .Where(c => !c.IsDeleted && !string.IsNullOrEmpty(c.EmployerName))
            .Select(c => c.EmployerName)
            .Distinct()
            .OrderBy(n => n)
            .ToListAsync(ct);

        var viewModel = new ContractingIndexViewModel
        {
            DashboardSummary = summary,
            Contracts = contracts,
            Filter = filter,
            EmployerNames = employerNames
        };

        return View(viewModel);
    }

    /// <summary>
    /// GET /Contracting/Create: فرم ایجاد قرارداد پیمانکاری جدید همراه با ماشین حساب مالی
    /// </summary>
    [HttpGet]
    [Route("Contracting/Create")]
    [PermissionAuthorize("Contracting.Create")]
    public IActionResult Create()
    {
        var model = new CreateContractDto
        {
            InsuranceType = ContractingInsuranceType.CivilConstruction_6_6,
            ContractorInsuranceRate = 1.6m,
            EmployerInsuranceRate = 5.0m,
            GoodPerformanceRetentionRate = 10.0m,
            VatRate = 10.0m,
            AdvancePaymentRate = 20.0m,
            // قرارداد جدید به‌صورت پیش‌فرض فعال ثبت می‌شود؛ کاربر می‌تواند
            // در صورت نیاز «پیش‌نویس» را از فرم انتخاب کند.
            Status = ContractingProjectStatus.Active
        };

        return View(model);
    }

    /// <summary>
    /// POST /Contracting/Create: ذخیره قرارداد پیمانکاری جدید
    /// </summary>
    [HttpPost]
    [Route("Contracting/Create")]
    [ValidateAntiForgeryToken]
    [PermissionAuthorize("Contracting.Create")]
    public async Task<IActionResult> Create(CreateContractDto dto, CancellationToken ct)
    {
        dto.SignDate = ContractingDateHelper.ParseJalaliDate(dto.SignDateShamsi) ?? dto.SignDate;
        dto.LandHandoverDate = ContractingDateHelper.ParseJalaliDate(dto.LandHandoverDateShamsi) ?? dto.LandHandoverDate;
        dto.InitialEndDate = ContractingDateHelper.ParseJalaliDate(dto.InitialEndDateShamsi) ?? dto.InitialEndDate;
        dto.CreatedByUserId = GetCurrentUserId();

        // اگر تاریخ پایان اولیه وارد نشده ولی مدت اولیه (روز) مشخص است،
        // تاریخ پایان را از تاریخ شروع (ابلاغ/تحویل زمین) + مدت محاسبه کن
        // تا «روزهای باقیمانده» در گرید صفر نشود.
        if (!dto.InitialEndDate.HasValue && dto.InitialDurationDays.HasValue && dto.InitialDurationDays.Value > 0)
        {
            var startBase = dto.SignDate ?? dto.LandHandoverDate;
            if (startBase.HasValue)
            {
                dto.InitialEndDate = startBase.Value.AddDays(dto.InitialDurationDays.Value);
            }
        }

        // اگر مدت اولیه خالی ولی هر دو تاریخ موجود است، مدت را محاسبه کن.
        if ((!dto.InitialDurationDays.HasValue || dto.InitialDurationDays.Value <= 0)
            && dto.InitialEndDate.HasValue && (dto.SignDate ?? dto.LandHandoverDate).HasValue)
        {
            var startBase = (dto.SignDate ?? dto.LandHandoverDate)!.Value;
            var days = (int)Math.Round((dto.InitialEndDate.Value.Date - startBase.Date).TotalDays);
            if (days > 0) dto.InitialDurationDays = days;
        }

        if (string.IsNullOrWhiteSpace(dto.ContractNumber) || string.IsNullOrWhiteSpace(dto.Title))
        {
            ModelState.AddModelError(string.Empty, "شماره قرارداد و عنوان پیمان الزامی است.");
        }

        if (!ModelState.IsValid)
        {
            if (Request.IsRhynoTabOrAjax())
            {
                return Json(new { success = false, message = "اطلاعات ارسالی نامعتبر است.", errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage) });
            }
            return View(dto);
        }

        try
        {
            var created = await _contractingService.CreateContractAsync(dto, ct);

            if (Request.IsRhynoTabOrAjax())
            {
                return Json(new
                {
                    success = true,
                    id = created.Id,
                    message = "قرارداد پیمانکاری با موفقیت ثبت شد.",
                    redirectUrl = Url.Action(nameof(Details), new { id = created.Id })
                });
            }

            return RedirectToAction(nameof(Details), new { id = created.Id });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating contracting contract {ContractNumber}", dto.ContractNumber);
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(dto);
        }
    }

    /// <summary>
    /// GET /Contracting/Edit/{id}: فرم ویرایش قرارداد پیمانکاری
    /// </summary>
    [HttpGet]
    [Route("Contracting/Edit/{id:int}")]
    [PermissionAuthorize("Contracting.Edit")]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var contract = await _contractingService.GetContractByIdAsync(id, ct);
        if (contract == null)
        {
            return NotFound();
        }

        var updateDto = new UpdateContractDto
        {
            Id = contract.Id,
            ContractNumber = contract.ContractNumber,
            Title = contract.Title,
            ProjectName = contract.ProjectName,
            ProjectLocation = contract.ProjectLocation,
            EmployerId = contract.EmployerId,
            EmployerName = contract.EmployerName,
            EmployerNationalId = contract.EmployerNationalId,
            WorkshopCode = contract.WorkshopCode,
            ContractRowCode = contract.ContractRowCode,
            RahkaranDetailCode = contract.RahkaranDetailCode,
            RahkaranContractCode = contract.RahkaranContractCode,
            Status = contract.Status,
            SignDate = contract.SignDate,
            SignDateShamsi = ContractingDateHelper.ToJalaliString(contract.SignDate),
            LandHandoverDate = contract.LandHandoverDate,
            LandHandoverDateShamsi = ContractingDateHelper.ToJalaliString(contract.LandHandoverDate),
            InitialEndDate = contract.InitialEndDate,
            InitialEndDateShamsi = ContractingDateHelper.ToJalaliString(contract.InitialEndDate),
            InitialDurationDays = contract.InitialDurationDays,
            InitialContractAmount = contract.InitialContractAmount,
            InsuranceType = contract.InsuranceType,
            ContractorInsuranceRate = contract.ContractorInsuranceRate,
            EmployerInsuranceRate = contract.EmployerInsuranceRate,
            GoodPerformanceRetentionRate = contract.GoodPerformanceRetentionRate,
            VatRate = contract.VatRate,
            AdvancePaymentRate = contract.AdvancePaymentRate,
            AdvancePaymentAmount = contract.AdvancePaymentAmount,
            HasArticle38Clearance = contract.HasArticle38Clearance,
            ClearanceNumber = contract.ClearanceNumber,
            ClearanceDate = contract.ClearanceDate,
            ClearanceDateShamsi = ContractingDateHelper.ToJalaliString(contract.ClearanceDate),
            Notes = contract.Notes
        };

        return View(updateDto);
    }

    /// <summary>
    /// POST /Contracting/Edit/{id}: به‌روزرسانی قرارداد پیمانکاری
    /// </summary>
    [HttpPost]
    [Route("Contracting/Edit/{id:int}")]
    [ValidateAntiForgeryToken]
    [PermissionAuthorize("Contracting.Edit")]
    public async Task<IActionResult> Edit(int id, UpdateContractDto dto, CancellationToken ct)
    {
        if (id != dto.Id)
        {
            return BadRequest("شناسه ارسالی با شناسه مسیر مطابقت ندارد.");
        }

        dto.SignDate = ContractingDateHelper.ParseJalaliDate(dto.SignDateShamsi) ?? dto.SignDate;
        dto.LandHandoverDate = ContractingDateHelper.ParseJalaliDate(dto.LandHandoverDateShamsi) ?? dto.LandHandoverDate;
        dto.InitialEndDate = ContractingDateHelper.ParseJalaliDate(dto.InitialEndDateShamsi) ?? dto.InitialEndDate;
        dto.ClearanceDate = ContractingDateHelper.ParseJalaliDate(dto.ClearanceDateShamsi) ?? dto.ClearanceDate;

        // همان منطق Create: استخراج تاریخ پایان یا مدت از یکدیگر تا «روزهای باقیمانده» درست باشد.
        if (!dto.InitialEndDate.HasValue && dto.InitialDurationDays.HasValue && dto.InitialDurationDays.Value > 0)
        {
            var startBase = dto.SignDate ?? dto.LandHandoverDate;
            if (startBase.HasValue)
            {
                dto.InitialEndDate = startBase.Value.AddDays(dto.InitialDurationDays.Value);
            }
        }

        if ((!dto.InitialDurationDays.HasValue || dto.InitialDurationDays.Value <= 0)
            && dto.InitialEndDate.HasValue && (dto.SignDate ?? dto.LandHandoverDate).HasValue)
        {
            var startBase = (dto.SignDate ?? dto.LandHandoverDate)!.Value;
            var days = (int)Math.Round((dto.InitialEndDate.Value.Date - startBase.Date).TotalDays);
            if (days > 0) dto.InitialDurationDays = days;
        }

        if (!ModelState.IsValid)
        {
            if (Request.IsRhynoTabOrAjax())
            {
                return Json(new { success = false, message = "اطلاعات ارسالی نامعتبر است." });
            }
            return View(dto);
        }

        try
        {
            await _contractingService.UpdateContractAsync(dto, ct);

            if (Request.IsRhynoTabOrAjax())
            {
                return Json(new
                {
                    success = true,
                    id = dto.Id,
                    message = "قرارداد پیمانکاری با موفقیت به‌روزرسانی شد.",
                    redirectUrl = Url.Action(nameof(Details), new { id = dto.Id })
                });
            }

            return RedirectToAction(nameof(Details), new { id = dto.Id });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating contract {ContractId}", id);
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(dto);
        }
    }

    /// <summary>
    /// POST /Contracting/Delete/{id}: حذف نرم قرارداد پیمانکاری
    /// </summary>
    [HttpPost]
    [Route("Contracting/Delete/{id:int}")]
    [ValidateAntiForgeryToken]
    [PermissionAuthorize("Contracting.Delete")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        try
        {
            var result = await _contractingService.DeleteContractAsync(id, ct);
            if (!result)
            {
                return Json(new { success = false, message = "قرارداد یافت نشد یا قبلاً حذف شده است." });
            }

            return Json(new { success = true, message = "قرارداد پیمانکاری با موفقیت حذف گردید." });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting contract {ContractId}", id);
            return Json(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// GET /Contracting/Details/{id}: کاک‌پیت جامع ۷‌گانه پیمان (اطلاعات کلی، دفتر بیمه، شرایط عمومی، الحاقیه‌ها، تضامین، صورت‌وضعیت‌ها و هشدارها)
    /// </summary>
    [HttpGet]
    [Route("Contracting/Details/{id:int}")]
    [PermissionAuthorize("Contracting.View")]
    public async Task<IActionResult> Details(int id, [FromQuery] string? activeTab, CancellationToken ct)
    {
        var contract = await _contractingService.GetContractByIdAsync(id, ct);
        if (contract == null)
        {
            return NotFound();
        }

        var creditSummary = await _insuranceCreditService.GetCreditSummaryAsync(id, ct);
        var insuranceEntries = await _insuranceCreditService.GetInsuranceEntriesAsync(id, ct);
        var clauses = await _contractingService.GetClausesAsync(id, ct);
        var amendments = await _contractingService.GetAmendmentsAsync(id, ct);
        var guarantees = await _contractingService.GetGuaranteesAsync(id, ct);
        var statements = await _contractingService.GetProgressStatementsAsync(id, ct);
        var subscriptions = await _contractingService.GetAlertSubscriptionsAsync(id, ct);
        var alertLogs = await _contractingService.GetAlertLogsAsync(id, ct);

        var viewModel = new ContractCockpitViewModel
        {
            Contract = contract,
            InsuranceCreditSummary = creditSummary,
            InsuranceEntries = insuranceEntries,
            Clauses = clauses,
            Amendments = amendments,
            Guarantees = guarantees,
            ProgressStatements = statements,
            AlertSubscriptions = subscriptions,
            AlertLogs = alertLogs,
            ActiveTab = string.IsNullOrWhiteSpace(activeTab) ? "overview" : activeTab.ToLowerInvariant()
        };

        return View(viewModel);
    }

    /// <summary>
    /// GET /Contracting/ExportInsuranceCardex/{id}: خروجی فایل اکسل کاردکس اعتبارات بیمه و صورت‌وضعیت‌ها (ClosedXML)
    /// </summary>
    [HttpGet]
    [Route("Contracting/ExportInsuranceCardex/{id:int}")]
    [PermissionAuthorize("Contracting.View")]
    public async Task<IActionResult> ExportInsuranceCardex(int id, CancellationToken ct)
    {
        try
        {
            var contract = await _contractingService.GetContractByIdAsync(id, ct);
            if (contract == null)
            {
                return NotFound(new { success = false, message = "قرارداد پیمانکاری مورد نظر یافت نشد." });
            }

            var fileBytes = await _excelExportService.ExportInsuranceCardexAsync(id, ct);
            if (fileBytes == null || fileBytes.Length == 0)
            {
                _logger.LogWarning("Insurance cardex export produced an empty file for contract {ContractId}", id);
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { success = false, message = "فایل اکسل تولیدشده خالی است. لطفاً داده‌های پیمان را بررسی کنید." });
            }

            var safeRowCode = string.IsNullOrWhiteSpace(contract.ContractRowCode) ? "Row" : contract.ContractRowCode;
            // Strip any character that is illegal in an HTTP header / filename.
            safeRowCode = string.Join("_", safeRowCode.Split(Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries));
            if (string.IsNullOrWhiteSpace(safeRowCode)) safeRowCode = "Row";

            var fileName = $"InsuranceCardex_{safeRowCode}_{DateTime.UtcNow:yyyyMMdd}.xlsx";

            // Explicit Content-Disposition with RFC 5987 filename* so Persian/Unicode
            // names survive, and so the browser treats the response as an attachment.
            Response.Headers["Content-Disposition"] =
                $"attachment; filename=\"{fileName}\"; filename*=UTF-8''{Uri.EscapeDataString(fileName)}";
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            Response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate";

            return File(fileBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error exporting insurance cardex for contract {ContractId}", id);
            // Return a machine-readable error so the client shows a toast instead of
            // hanging on a stuck "در حال بارگذاری..." tab or downloading a broken file.
            return StatusCode(StatusCodes.Status500InternalServerError, new
            {
                success = false,
                message = "خطا در استخراج اکسل کاردکس: " + ex.Message
            });
        }
    }

    /// <summary>
    /// GET /Contracting/AlertSettings: صفحه تنظیمات سراسری درگاه پیامک، آستانه‌ها و اتصال به راهکاران
    /// </summary>
    [HttpGet]
    [Route("Contracting/AlertSettings")]
    [PermissionAuthorize("Contracting.ManageAlerts")]
    public async Task<IActionResult> AlertSettings(CancellationToken ct)
    {
        var smsOptions = _smsOptionsMonitor.CurrentValue;
        var rahkaranOptions = _rahkaranOptionsMonitor.CurrentValue;

        const string tenantId = "default";
        var overrides = await _platformContext.TenantSettings
            .AsNoTracking()
            .Where(s => s.TenantId == tenantId && s.Key.StartsWith("Contracting."))
            .ToDictionaryAsync(s => s.Key, s => s.Value, ct);

        string GetSetting(string key, string? fallback) =>
            overrides.TryGetValue(key, out var v) && !string.IsNullOrWhiteSpace(v) ? v : (fallback ?? string.Empty);

        var model = new ContractingAlertSettingsViewModel
        {
            Provider = GetSetting("Contracting.Sms.Provider", smsOptions.Provider),
            ApiKey = GetSetting("Contracting.Sms.ApiKey", smsOptions.ApiKey),
            SenderNumber = GetSetting("Contracting.Sms.LineNumber", smsOptions.LineNumber),
            EndpointUrl = GetSetting("Contracting.Sms.EndpointUrl", smsOptions.EndpointUrl),
            EnableDailyJob = bool.TryParse(GetSetting("Contracting.Sms.Enabled", smsOptions.Enabled.ToString()), out var en) ? en : smsOptions.Enabled,
            DailyAlertRunHour = int.TryParse(GetSetting("Contracting.Sms.DailyRunHour", "8"), out var hr) ? hr : 8,
            DefaultRialThresholdsCsv = GetSetting("Contracting.Alerts.RialThresholds", "75,85,90,95,100"),
            DefaultDaysThresholdsCsv = GetSetting("Contracting.Alerts.DaysThresholds", "30,15,10,5,1,0"),
            RahkaranConnectionString = GetSetting("Contracting.Rahkaran.ConnectionString", rahkaranOptions.ConnectionString),
            RahkaranRoundingTolerance = decimal.TryParse(GetSetting("Contracting.Rahkaran.RoundingTolerance", rahkaranOptions.RoundingTolerance.ToString(CultureInfo.InvariantCulture)), NumberStyles.Any, CultureInfo.InvariantCulture, out var tol) ? tol : rahkaranOptions.RoundingTolerance,
            RahkaranQueryTemplate = GetSetting("Contracting.Rahkaran.QueryTemplate", rahkaranOptions.QueryTemplate)
        };

        return View(model);
    }

    /// <summary>
    /// POST /Contracting/AlertSettings: ذخیره تنظیمات درگاه پیامک و نگاشت پایگاه داده راهکاران
    /// </summary>
    [HttpPost]
    [Route("Contracting/AlertSettings")]
    [ValidateAntiForgeryToken]
    [PermissionAuthorize("Contracting.ManageAlerts")]
    public async Task<IActionResult> SaveAlertSettings([FromForm] ContractingAlertSettingsViewModel model, CancellationToken ct)
    {
        const string tenantId = "default";

        async Task UpsertSetting(string key, string? value)
        {
            var existing = await _platformContext.TenantSettings.FirstOrDefaultAsync(s => s.TenantId == tenantId && s.Key == key, ct);
            if (existing == null)
            {
                _platformContext.TenantSettings.Add(new TenantSetting
                {
                    TenantId = tenantId,
                    Key = key,
                    Value = value ?? string.Empty
                });
            }
            else
            {
                existing.Value = value ?? string.Empty;
            }
        }

        await UpsertSetting("Contracting.Sms.Provider", model.Provider);
        await UpsertSetting("Contracting.Sms.ApiKey", model.ApiKey);
        await UpsertSetting("Contracting.Sms.LineNumber", model.SenderNumber);
        await UpsertSetting("Contracting.Sms.EndpointUrl", model.EndpointUrl);
        await UpsertSetting("Contracting.Sms.Enabled", model.EnableDailyJob.ToString());
        await UpsertSetting("Contracting.Sms.DailyRunHour", model.DailyAlertRunHour.ToString());
        await UpsertSetting("Contracting.Alerts.RialThresholds", model.DefaultRialThresholdsCsv);
        await UpsertSetting("Contracting.Alerts.DaysThresholds", model.DefaultDaysThresholdsCsv);
        await UpsertSetting("Contracting.Rahkaran.ConnectionString", model.RahkaranConnectionString);
        await UpsertSetting("Contracting.Rahkaran.RoundingTolerance", model.RahkaranRoundingTolerance.ToString(CultureInfo.InvariantCulture));
        await UpsertSetting("Contracting.Rahkaran.QueryTemplate", model.RahkaranQueryTemplate);

        await _platformContext.SaveChangesAsync(ct);

        if (Request.IsRhynoTabOrAjax())
        {
            return Json(new { success = true, message = "تنظیمات پیامک و پایگاه داده راهکاران با موفقیت ذخیره شد." });
        }

        TempData["SuccessMessage"] = "تنظیمات پیامک و پایگاه داده راهکاران با موفقیت ذخیره شد.";
        return RedirectToAction(nameof(AlertSettings));
    }

    /// <summary>
    /// POST /Contracting/Rahkaran/TestConnection: تست اجرای کوئری و برقراری اتصال با پایگاه داده راهکاران
    /// </summary>
    [HttpPost]
    [Route("Contracting/Rahkaran/TestConnection")]
    [Route("Contracting/Api/Rahkaran/TestConnection")]
    [ValidateAntiForgeryToken]
    [PermissionAuthorize("Contracting.ManageAlerts")]
    public async Task<IActionResult> TestRahkaranConnection([FromBody] TestRahkaranQueryRequest? request, CancellationToken ct)
    {
        var result = await _rahkaranClient.TestConnectionAsync(request?.ConnectionString, request?.QueryTemplate, ct);
        return Json(new
        {
            success = result.Success,
            message = result.Message,
            sampleCount = result.SampleCount
        });
    }

    // ══════════════════════════════════════════════════════════════════════════
    //  سرویس‌ها و نقاط انتهایی ایجکس (AJAX / JSON Endpoints)
    // ══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// POST /Contracting/CalculatePreview: محاسبه زنده و سمت سرور فیلدهای مالی، کسورات و سقف بیمه ۶.۶٪
    /// </summary>
    [HttpPost]
    [Route("Contracting/CalculatePreview")]
    [Route("Contracting/Api/CalculatePreview")]
    [PermissionAuthorize("Contracting.View")]
    public IActionResult CalculatePreview([FromBody] CalculatePreviewRequest? request)
    {
        if (request == null)
        {
            return BadRequest(new { success = false, message = "درخواست نامعتبر است." });
        }

        var result = _calculationService.CalculateFinancials(
            request.EffectiveAmount,
            request.ContractorInsRate,
            request.EmployerInsRate,
            request.RetentionRate,
            request.VatRate);

        return Json(new { success = true, data = result });
    }

    /// <summary>
    /// GET /Contracting/CreditSummary/{id}: دریافت خلاصه اعتبار ریالی و زمانی بیمه و تحلیل نرخ سوخت
    /// </summary>
    [HttpGet]
    [Route("Contracting/CreditSummary/{id:int}")]
    [Route("Contracting/Api/CreditSummary/{id:int}")]
    [PermissionAuthorize("Contracting.View")]
    public async Task<IActionResult> CreditSummary(int id, CancellationToken ct)
    {
        try
        {
            var summary = await _insuranceCreditService.GetCreditSummaryAsync(id, ct);
            return Json(new { success = true, data = summary });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting credit summary for contract {ContractId}", id);
            return Json(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// POST /Contracting/Insurance/Preview: بررسی بلادرنگ امکان عبور از سقف ۶.۶٪ قبل از ثبت لیست بیمه ماهانه
    /// </summary>
    [HttpPost]
    [Route("Contracting/Insurance/Preview")]
    [Route("Contracting/Api/Insurance/Preview")]
    [PermissionAuthorize("Contracting.ManageInsurance")]
    public async Task<IActionResult> InsurancePreview([FromBody] InsurancePreviewRequest? request, CancellationToken ct)
    {
        if (request == null || request.ContractId <= 0)
        {
            return BadRequest(new { success = false, message = "اطلاعات ارزیابی نامعتبر است." });
        }

        var preview = await _insuranceCreditService.PreviewInsuranceEntryAsync(
            request.ContractId,
            request.ProposedAmount,
            request.ExcludeEntryId,
            ct);

        return Json(new { success = true, data = preview });
    }

    /// <summary>
    /// POST /Contracting/Insurance/Save: ایجاد یا ویرایش ردیف لیست ماهانه بیمه همراه با آپلود فیش پرداخت و کنترل سقف
    /// </summary>
    [HttpPost]
    [Route("Contracting/Insurance/Save")]
    [ValidateAntiForgeryToken]
    [PermissionAuthorize("Contracting.ManageInsurance")]
    public async Task<IActionResult> SaveInsuranceEntry([FromForm] SaveInsuranceEntryDto dto, IFormFile? receiptFile, CancellationToken ct)
    {
        try
        {
            dto.PaidDate = ContractingDateHelper.ParseJalaliDate(dto.PaidDateShamsi) ?? dto.PaidDate;
            dto.CurrentUserId = GetCurrentUserId();

            if (receiptFile != null && receiptFile.Length > 0)
            {
                var uploadedPath = await SaveUploadedFileAsync(receiptFile, "receipts", ct);
                dto.ReceiptFilePath = uploadedPath;
            }

            var canApproveOverrun = await HasPermissionAsync("Contracting.ApproveOverrun");

            if (dto.IsOverrunAcknowledged && !canApproveOverrun)
            {
                return Json(new
                {
                    success = false,
                    requiresAcknowledgment = true,
                    canAcknowledge = false,
                    message = "ثبت این ردیف به دلیل اضافه مصرف نیاز به تایید مازاد سقف بیمه دارد و شما دسترسی Contracting.ApproveOverrun را ندارید."
                });
            }

            var result = await _insuranceCreditService.AddOrUpdateInsuranceEntryAsync(dto, ct);

            if (!result.Success && result.RequiresAcknowledgment)
            {
                return Json(new
                {
                    success = false,
                    requiresAcknowledgment = true,
                    canAcknowledge = canApproveOverrun,
                    validationResult = result.ValidationResult,
                    message = result.Message
                });
            }

            // خلاصه به‌روز اعتبار و وضعیت سلامت پس از ثبت، جهت به‌روزرسانی آنی KPI و نوار سقف
            ContractInsuranceCreditSummaryDto? creditSummary = null;
            try
            {
                creditSummary = await _insuranceCreditService.GetCreditSummaryAsync(dto.ConstructionContractId, ct);
            }
            catch (Exception summaryEx)
            {
                _logger.LogWarning(summaryEx, "Could not refresh credit summary after saving insurance entry for contract {ContractId}", dto.ConstructionContractId);
            }

            return Json(new
            {
                success = result.Success,
                message = result.Message ?? "ردیف بیمه با موفقیت ثبت شد.",
                data = result.Entry,
                validationResult = result.ValidationResult,
                creditSummary,
                health = creditSummary == null ? null : new
                {
                    status = creditSummary.HealthStatus,
                    title = creditSummary.HealthStatusTitle,
                    usagePercent = creditSummary.RialUsagePercent,
                    isOverrun = creditSummary.IsOverrun,
                    overrunAmount = creditSummary.OverrunAmount,
                    totalCeiling = creditSummary.TotalInsuranceCeiling,
                    totalUsed = creditSummary.TotalUsedInsurance,
                    remainingCredit = creditSummary.RemainingRialCredit
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving insurance entry for contract {ContractId}", dto.ConstructionContractId);
            return Json(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// DELETE /Contracting/Insurance/{entryId}: حذف ردیف لیست ماهانه بیمه
    /// </summary>
    [HttpPost]
    [HttpDelete]
    [Route("Contracting/Insurance/{entryId:int}")]
    [Route("Contracting/Insurance/Delete/{entryId:int}")]
    [ValidateAntiForgeryToken]
    [PermissionAuthorize("Contracting.ManageInsurance")]
    public async Task<IActionResult> DeleteInsuranceEntry(int entryId, CancellationToken ct)
    {
        try
        {
            var success = await _insuranceCreditService.DeleteInsuranceEntryAsync(entryId, ct);
            if (!success)
            {
                return Json(new { success = false, message = "ردیف بیمه یافت نشد." });
            }

            return Json(new { success = true, message = "ردیف بیمه با موفقیت حذف شد." });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting insurance entry {EntryId}", entryId);
            return Json(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// POST /Contracting/Clauses/Save: ایجاد یا ویرایش ماده و شرایط پیمان
    /// </summary>
    [HttpPost]
    [Route("Contracting/Clauses/Save")]
    [ValidateAntiForgeryToken]
    [PermissionAuthorize("Contracting.Edit")]
    public async Task<IActionResult> SaveClause([FromBody] CreateClauseDto dto, CancellationToken ct)
    {
        try
        {
            dto.DueDate = ContractingDateHelper.ParseJalaliDate(dto.DueDateShamsi) ?? dto.DueDate;

            if (string.IsNullOrWhiteSpace(dto.ClauseNumber) || string.IsNullOrWhiteSpace(dto.Title))
            {
                return Json(new { success = false, message = "شماره ماده و عنوان الزامی است." });
            }

            var clause = await _contractingService.AddClauseAsync(dto, ct);
            return Json(new
            {
                success = true,
                data = new
                {
                    id = clause.Id,
                    constructionContractId = clause.ConstructionContractId,
                    clauseNumber = clause.ClauseNumber,
                    title = clause.Title,
                    category = clause.Category,
                    fullText = clause.FullText,
                    obligationOwner = clause.ObligationOwner,
                    dueDate = clause.DueDate,
                    status = clause.Status,
                    complianceNotes = clause.ComplianceNotes,
                    sortOrder = clause.SortOrder
                },
                message = "ماده پیمان با موفقیت ثبت شد."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving clause for contract {ContractId}", dto.ConstructionContractId);
            return Json(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// DELETE /Contracting/Clauses/{clauseId}: حذف ماده پیمان
    /// </summary>
    [HttpPost]
    [HttpDelete]
    [Route("Contracting/Clauses/{clauseId:int}")]
    [Route("Contracting/Clauses/Delete/{clauseId:int}")]
    [ValidateAntiForgeryToken]
    [PermissionAuthorize("Contracting.Edit")]
    public async Task<IActionResult> DeleteClause(int clauseId, CancellationToken ct)
    {
        try
        {
            var result = await _contractingService.DeleteClauseAsync(clauseId, ct);
            return Json(new { success = result, message = result ? "ماده پیمان با موفقیت حذف شد." : "ماده پیمان یافت نشد." });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting clause {ClauseId}", clauseId);
            return Json(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// POST /Contracting/Clauses/ImportStandardTemplate/{contractId}: بارگذاری دسته‌ای شرایط عمومی پیمان نشریه ۴۳۱۱
    /// </summary>
    [HttpPost]
    [Route("Contracting/Clauses/ImportStandardTemplate/{contractId:int}")]
    [ValidateAntiForgeryToken]
    [PermissionAuthorize("Contracting.Edit")]
    public async Task<IActionResult> ImportStandardTemplate(int contractId, CancellationToken ct)
    {
        try
        {
            var count = await _contractingService.BulkImportStandardGeneralConditionsAsync(contractId, ct);
            return Json(new
            {
                success = true,
                importedCount = count,
                message = $"تعداد {count} ماده استاندارد شرایط عمومی پیمان (نشریه ۴۳۱۱) با موفقیت وارد شد."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error importing standard clauses for contract {ContractId}", contractId);
            return Json(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// POST /Contracting/Amendments/Save: ایجاد یا ویرایش الحاقیه زمانی/مالی (همراه با به‌روزرسانی خودکار مبالغ موثر و اعتبار بیمه)
    /// </summary>
    [HttpPost]
    [Route("Contracting/Amendments/Save")]
    [ValidateAntiForgeryToken]
    [PermissionAuthorize("Contracting.Edit")]
    public async Task<IActionResult> SaveAmendment([FromForm] CreateAmendmentDto dto, IFormFile? attachmentFile, CancellationToken ct)
    {
        try
        {
            dto.SignDate = ContractingDateHelper.ParseJalaliDate(dto.SignDateShamsi) ?? dto.SignDate;
            dto.NewEffectiveEndDate = ContractingDateHelper.ParseJalaliDate(dto.NewEffectiveEndDateShamsi) ?? dto.NewEffectiveEndDate;

            if (attachmentFile != null && attachmentFile.Length > 0)
            {
                dto.AttachmentPath = await SaveUploadedFileAsync(attachmentFile, "amendments", ct);
            }

            var amendment = await _contractingService.AddAmendmentAsync(dto, ct);

            // محاسبه مجدد و دریافت وضعیت به‌روز سقف و اعتبار بیمه
            var creditSummary = await _insuranceCreditService.GetCreditSummaryAsync(dto.ConstructionContractId, ct);
            var updatedContract = await _contractingService.GetContractByIdAsync(dto.ConstructionContractId, ct);

            return Json(new
            {
                success = true,
                data = new
                {
                    id = amendment.Id,
                    constructionContractId = amendment.ConstructionContractId,
                    amendmentNumber = amendment.AmendmentNumber,
                    title = amendment.Title,
                    type = amendment.Type,
                    signDate = amendment.SignDate,
                    amountDelta = amendment.AmountDelta,
                    durationDeltaDays = amendment.DurationDeltaDays,
                    newEffectiveEndDate = amendment.NewEffectiveEndDate,
                    isApproved = amendment.IsApproved,
                    attachmentPath = amendment.AttachmentPath,
                    description = amendment.Description
                },
                contract = updatedContract,
                creditSummary,
                message = "الحاقیه با موفقیت ثبت شد و محاسبات مالی پیمان به‌روز گردید."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving amendment for contract {ContractId}", dto.ConstructionContractId);
            return Json(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// DELETE /Contracting/Amendments/{amendmentId}: حذف الحاقیه
    /// </summary>
    [HttpPost]
    [HttpDelete]
    [Route("Contracting/Amendments/{amendmentId:int}")]
    [Route("Contracting/Amendments/Delete/{amendmentId:int}")]
    [ValidateAntiForgeryToken]
    [PermissionAuthorize("Contracting.Edit")]
    public async Task<IActionResult> DeleteAmendment(int amendmentId, CancellationToken ct)
    {
        try
        {
            var result = await _contractingService.DeleteAmendmentAsync(amendmentId, ct);
            return Json(new { success = result, message = result ? "الحاقیه با موفقیت حذف شد." : "الحاقیه یافت نشد." });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting amendment {AmendmentId}", amendmentId);
            return Json(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// POST /Contracting/Guarantees/Save: ثبت یا ویرایش ضمانت‌نامه بانکی یا حسن انجام تعهدات
    /// </summary>
    [HttpPost]
    [Route("Contracting/Guarantees/Save")]
    [ValidateAntiForgeryToken]
    [PermissionAuthorize("Contracting.Edit")]
    public async Task<IActionResult> SaveGuarantee([FromForm] CreateGuaranteeDto dto, IFormFile? attachmentFile, CancellationToken ct)
    {
        try
        {
            dto.IssueDate = ContractingDateHelper.ParseJalaliDate(dto.IssueDateShamsi) ?? dto.IssueDate;
            dto.ExpiryDate = ContractingDateHelper.ParseJalaliDate(dto.ExpiryDateShamsi) ?? dto.ExpiryDate;

            if (attachmentFile != null && attachmentFile.Length > 0)
            {
                dto.AttachmentPath = await SaveUploadedFileAsync(attachmentFile, "guarantees", ct);
            }

            var guarantee = await _contractingService.AddGuaranteeAsync(dto, ct);
            return Json(new
            {
                success = true,
                data = new
                {
                    id = guarantee.Id,
                    constructionContractId = guarantee.ConstructionContractId,
                    guaranteeType = guarantee.GuaranteeType,
                    bankName = guarantee.BankName,
                    guaranteeNumber = guarantee.GuaranteeNumber,
                    amount = guarantee.Amount,
                    issueDate = guarantee.IssueDate,
                    expiryDate = guarantee.ExpiryDate,
                    status = guarantee.Status,
                    attachmentPath = guarantee.AttachmentPath,
                    notes = guarantee.Notes
                },
                message = "ضمانت‌نامه با موفقیت ثبت شد."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving guarantee for contract {ContractId}", dto.ConstructionContractId);
            return Json(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// DELETE /Contracting/Guarantees/{guaranteeId}: حذف ضمانت‌نامه
    /// </summary>
    [HttpPost]
    [HttpDelete]
    [Route("Contracting/Guarantees/{guaranteeId:int}")]
    [Route("Contracting/Guarantees/Delete/{guaranteeId:int}")]
    [ValidateAntiForgeryToken]
    [PermissionAuthorize("Contracting.Edit")]
    public async Task<IActionResult> DeleteGuarantee(int guaranteeId, CancellationToken ct)
    {
        try
        {
            var result = await _contractingService.DeleteGuaranteeAsync(guaranteeId, ct);
            return Json(new { success = result, message = result ? "ضمانت‌نامه با موفقیت حذف شد." : "ضمانت‌نامه یافت نشد." });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting guarantee {GuaranteeId}", guaranteeId);
            return Json(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// POST /Contracting/Statements/SyncRahkaran/{contractId}: همگام‌سازی صورت‌وضعیت‌ها از راهکاران و مغایرت‌یابی کسورات
    /// </summary>
    [HttpPost]
    [Route("Contracting/Statements/SyncRahkaran/{contractId:int}")]
    [ValidateAntiForgeryToken]
    [PermissionAuthorize("Contracting.SyncRahkaran")]
    public async Task<IActionResult> SyncRahkaranStatements(int contractId, CancellationToken ct)
    {
        try
        {
            var syncResult = await _syncService.SyncContractStatementsAsync(contractId, ct);
            return Json(new
            {
                success = syncResult.Success,
                data = syncResult,
                message = syncResult.Success
                    ? $"همگام‌سازی راهکاران پایان یافت. ({syncResult.InsertedCount} صورت‌وضعیت جدید، {syncResult.UpdatedCount} به‌روزرسانی شده، {syncResult.DiscrepancyCount} دارای مغایرت)"
                    : syncResult.ErrorMessage
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error syncing Rahkaran statements for contract {ContractId}", contractId);
            return Json(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// POST /Contracting/Statements/SaveManual: ثبت دستی صورت‌وضعیت کارکرد (پشتیبان هنگام قطعی راهکاران)
    /// </summary>
    [HttpPost]
    [Route("Contracting/Statements/SaveManual")]
    [ValidateAntiForgeryToken]
    [PermissionAuthorize("Contracting.SyncRahkaran")]
    public async Task<IActionResult> SaveManualStatement([FromBody] CreateProgressStatementDto dto, CancellationToken ct)
    {
        try
        {
            dto.StatementDate = ContractingDateHelper.ParseJalaliDate(dto.StatementDateShamsi) ?? dto.StatementDate;
            dto.RahkaranVoucherDate = ContractingDateHelper.ParseJalaliDate(dto.RahkaranVoucherDateShamsi) ?? dto.RahkaranVoucherDate;

            var statement = await _contractingService.CreateManualProgressStatementAsync(dto, ct);
            return Json(new
            {
                success = true,
                data = new
                {
                    id = statement.Id,
                    constructionContractId = statement.ConstructionContractId,
                    sourceSystem = statement.SourceSystem,
                    statementNumber = statement.StatementNumber,
                    statementType = statement.StatementType,
                    statementDate = statement.StatementDate,
                    grossCumulativeAmount = statement.GrossCumulativeAmount,
                    currentPeriodGrossAmount = statement.CurrentPeriodGrossAmount,
                    approvedAmount = statement.ApprovedAmount,
                    retentionDeductionAmount = statement.RetentionDeductionAmount,
                    employerInsuranceWithheldAmount = statement.EmployerInsuranceWithheldAmount,
                    advanceAmortizationAmount = statement.AdvanceAmortizationAmount,
                    taxOrOtherDeductions = statement.TaxOrOtherDeductions,
                    vatAmount = statement.VatAmount,
                    netPayableAmount = statement.NetPayableAmount,
                    rahkaranVoucherNumber = statement.RahkaranVoucherNumber,
                    rahkaranVoucherDate = statement.RahkaranVoucherDate,
                    hasDiscrepancy = statement.HasDiscrepancy,
                    discrepancyNotes = statement.DiscrepancyNotes,
                    createdAtUtc = statement.CreatedAtUtc
                },
                message = "صورت‌وضعیت دستی با موفقیت ثبت و مغایرت‌یابی شد."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving manual statement for contract {ContractId}", dto.ConstructionContractId);
            return Json(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// DELETE /Contracting/Statements/{statementId}: حذف صورت‌وضعیت
    /// </summary>
    [HttpPost]
    [HttpDelete]
    [Route("Contracting/Statements/{statementId:int}")]
    [Route("Contracting/Statements/Delete/{statementId:int}")]
    [ValidateAntiForgeryToken]
    [PermissionAuthorize("Contracting.SyncRahkaran")]
    public async Task<IActionResult> DeleteStatement(int statementId, CancellationToken ct)
    {
        try
        {
            var result = await _contractingService.DeleteProgressStatementAsync(statementId, ct);
            return Json(new { success = result, message = result ? "صورت‌وضعیت با موفقیت حذف شد." : "صورت‌وضعیت یافت نشد." });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting statement {StatementId}", statementId);
            return Json(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// GET /Contracting/UsersLookup: جستجوی کاربران فعال سامانه برای انتساب دریافت‌کنندگان هشدار
    /// </summary>
    [HttpGet]
    [Route("Contracting/UsersLookup")]
    [Route("Contracting/Api/UsersLookup")]
    [PermissionAuthorize("Contracting.View")]
    public async Task<IActionResult> UsersLookup([FromQuery] string? term, CancellationToken ct)
    {
        try
        {
            var query = _officeContext.Users
                .AsNoTracking()
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(term))
            {
                var normalizedTerm = PersianTextNormalizer.NormalizeText(term.Trim());
                query = query.Where(u => (u.FullName != null && u.FullName.Contains(normalizedTerm))
                                      || (u.UserName != null && u.UserName.Contains(normalizedTerm))
                                      || (u.PhoneNumber != null && u.PhoneNumber.Contains(normalizedTerm)));
            }

            var users = await query
                .OrderBy(u => u.FullName ?? u.UserName)
                .Take(50)
                .ToListAsync(ct);

            var deptIds = users.Where(u => u.DepartmentId.HasValue).Select(u => u.DepartmentId!.Value).Distinct().ToList();
            var deptMap = deptIds.Count > 0
                ? await _officeContext.Departments.AsNoTracking().Where(d => deptIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.Name, ct)
                : new Dictionary<int, string>();

            var dtos = users.Select(u => new ContractingUserLookupDto
            {
                Id = u.Id,
                FullName = u.FullName ?? u.UserName ?? "بی‌نام",
                PhoneNumber = u.PhoneNumber,
                Department = u.DepartmentId.HasValue && deptMap.TryGetValue(u.DepartmentId.Value, out var deptName) ? deptName : null
            }).ToList();

            return Json(new { success = true, data = dtos });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in UsersLookup");
            return Json(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// POST /Contracting/Alerts/SaveSubscription: ثبت یا ویرایش اشتراک هشدار چندکاناله (پیامک و درون‌برنامه‌ای)
    /// </summary>
    [HttpPost]
    [Route("Contracting/Alerts/SaveSubscription")]
    [ValidateAntiForgeryToken]
    [PermissionAuthorize("Contracting.ManageAlerts")]
    public async Task<IActionResult> SaveAlertSubscription([FromBody] CreateAlertSubscriptionDto dto, CancellationToken ct)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(dto.RecipientFullName) || string.IsNullOrWhiteSpace(dto.MobileNumber))
            {
                return Json(new { success = false, message = "نام مخاطب و شماره موبایل الزامی است." });
            }

            var sub = await _contractingService.AddAlertSubscriptionAsync(dto, ct);
            return Json(new
            {
                success = true,
                data = new
                {
                    id = sub.Id,
                    constructionContractId = sub.ConstructionContractId,
                    userId = sub.UserId,
                    recipientFullName = sub.RecipientFullName,
                    mobileNumber = sub.MobileNumber,
                    channel = sub.Channel,
                    rialWarningThresholdsCsv = sub.RialWarningThresholdsCsv,
                    daysWarningThresholdsCsv = sub.DaysWarningThresholdsCsv,
                    notifyOnOverrun = sub.NotifyOnOverrun,
                    isActive = sub.IsActive,
                    createdAtUtc = sub.CreatedAtUtc
                },
                message = "اشتراک هشدار با موفقیت ثبت گردید."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving alert subscription for contract {ContractId}", dto.ConstructionContractId);
            return Json(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// DELETE /Contracting/Alerts/Subscription/{subId}: حذف اشتراک هشدار
    /// </summary>
    [HttpPost]
    [HttpDelete]
    [Route("Contracting/Alerts/Subscription/{subId:int}")]
    [Route("Contracting/Alerts/Subscription/Delete/{subId:int}")]
    [ValidateAntiForgeryToken]
    [PermissionAuthorize("Contracting.ManageAlerts")]
    public async Task<IActionResult> DeleteAlertSubscription(int subId, CancellationToken ct)
    {
        try
        {
            var result = await _contractingService.DeleteAlertSubscriptionAsync(subId, ct);
            return Json(new { success = result, message = result ? "اشتراک هشدار با موفقیت حذف شد." : "اشتراک یافت نشد." });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting alert subscription {SubId}", subId);
            return Json(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// POST /Contracting/Alerts/TriggerNow/{contractId}: اجرای فوری و دستی موتور ارزیابی هشدارهای قرارداد
    /// </summary>
    [HttpPost]
    [Route("Contracting/Alerts/TriggerNow/{contractId:int}")]
    [ValidateAntiForgeryToken]
    [PermissionAuthorize("Contracting.ManageAlerts")]
    public async Task<IActionResult> TriggerAlertsNow(int contractId, CancellationToken ct)
    {
        try
        {
            var evaluationResult = await _contractingService.TriggerContractAlertEvaluationAsync(contractId, forceResend: true, ct);
            return Json(new
            {
                success = true,
                data = evaluationResult,
                message = $"ارزیابی هشدارها انجام شد: {evaluationResult.TriggeredAlertsCount} هشدار بررسی شد ({evaluationResult.SmsSentCount} پیامک، {evaluationResult.InAppSentCount} اعلان درون‌برنامه‌ای)."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error triggering alerts evaluation for contract {ContractId}", contractId);
            return Json(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// POST /Contracting/Alerts/SendTestSms: ارسال پیامک تست جهت اطمینان از عملکرد درگاه
    /// </summary>
    [HttpPost]
    [Route("Contracting/Alerts/SendTestSms")]
    [ValidateAntiForgeryToken]
    [PermissionAuthorize("Contracting.ManageAlerts")]
    public async Task<IActionResult> SendTestSms([FromBody] SendTestSmsRequest? request, CancellationToken ct)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.MobileNumber))
        {
            return Json(new { success = false, message = "شماره موبایل الزامی است." });
        }

        var message = string.IsNullOrWhiteSpace(request.Message)
            ? "این یک پیامک آزمایشی از سامانه اتوماسیون پیمانکاری ساختمانی است."
            : request.Message;

        var result = await _smsSender.SendAsync(request.MobileNumber, message, ct);
        return Json(new
        {
            success = result.IsSuccess,
            provider = result.Provider,
            providerMessageId = result.MessageId,
            message = result.IsSuccess ? "پیامک با موفقیت ارسال شد." : result.ErrorMessage
        });
    }
}
