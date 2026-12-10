using OfficeAutomation.Services.Licensing;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OfficeAutomation.Filters;
using OfficeAutomation.Models;
using OfficeAutomation.DTOs.Api.v1;
using OfficeAutomation.Modules.Finance.Application;
using OfficeAutomation.Services;
using OfficeAutomation.Services.Security;
using OfficeAutomation.Modules.Finance.Domain;
using OfficeAutomation.Modules.Finance.Infrastructure.Persistence;
using OfficeAutomation.Modules.Workflow.Infrastructure.Persistence;

namespace OfficeAutomation.Controllers.Financial
{
    [Authorize]
    [RequireAccessArea("Finance")]
    [RequiresModule(LicensableModules.Financial)]
public class VouchersController : Controller
    {
        private readonly FinanceDbContext _context;
        private readonly FinanceLedgerService _ledgerService;

        public VouchersController(FinanceDbContext context, FinanceLedgerService ledgerService)
        {
            _context = context;
            _ledgerService = ledgerService;
        }

        public class VoucherActionRequest
        {
            public string? Reason { get; set; }
        }

        /// <summary>بررسی سند (موقت → بررسی شده).</summary>
        [HttpPost("/api/vouchers/{id:int}/review")]
        [PermissionAuthorize("Finance.Edit")]
        public async Task<IActionResult> ReviewVoucher(int id)
        {
            return await ProgressVoucher(id, VoucherStatus.Reviewed, "بررسی");
        }

        /// <summary>تأیید سند (بررسی شده → تأیید).</summary>
        [HttpPost("/api/vouchers/{id:int}/approve")]
        [PermissionAuthorize("Finance.Edit")]
        public async Task<IActionResult> ApproveVoucher(int id)
        {
            return await ProgressVoucher(id, VoucherStatus.Approved, "تأیید");
        }

        private async Task<IActionResult> ProgressVoucher(int id, VoucherStatus target, string actionName)
        {
            try
            {
                var voucher = await _ledgerService.ChangeVoucherStatusAsync(id, target);
                return Ok(new { id = voucher.Id, status = voucher.Status.ToString(), message = $"سند {voucher.VoucherNumber ?? voucher.SequenceNumber} {actionName} شد." });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        /// <summary>ثبت یادآوری برای سند انتخابی (در مرکز اعلان‌های کاربر جاری نمایش داده می‌شود).</summary>
        [HttpPost("/api/vouchers/{id:int}/remind")]
        [PermissionAuthorize("Finance.View")]
        public async Task<IActionResult> RemindVoucher(int id, [FromBody] VoucherActionRequest? request)
        {
            var voucher = await _context.VoucherHeaders.AsNoTracking()
                .Select(v => new { v.Id, v.VoucherNumber, v.SequenceNumber, v.Description })
                .FirstOrDefaultAsync(v => v.Id == id);
            if (voucher == null) return NotFound(new { message = "سند یافت نشد." });

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            var notificationService = HttpContext.RequestServices.GetRequiredService<NotificationService>();
            await notificationService.UpsertActiveAsync(
                userId,
                "یادآوری سند حسابداری",
                $"یادآوری برای سند {voucher.VoucherNumber ?? voucher.SequenceNumber}" +
                    (string.IsNullOrWhiteSpace(request?.Reason) ? "" : ": " + request.Reason.Trim()) +
                    (string.IsNullOrWhiteSpace(voucher.Description) ? "" : " — " + voucher.Description),
                severity: NotificationSeverity.Warning,
                linkUrl: "/Finance/Vouchers/Edit/" + voucher.Id,
                sourceModule: "Finance",
                sourceEntityType: "VoucherReminder",
                sourceEntityId: voucher.Id);

            return Ok(new { message = "یادآوری ثبت شد و در مرکز اعلان‌ها نمایش داده می‌شود." });
        }

        /// <summary>فهرست پیوست‌های سند.</summary>
        [HttpGet("/api/vouchers/{id:int}/attachments")]
        public async Task<IActionResult> GetAttachments(int id)
        {
            var archive = HttpContext.RequestServices.GetRequiredService<IWorkflowDbContext>();
            var items = await archive.DocumentArchiveItems.AsNoTracking()
                .Where(d => d.RelatedEntityType == "Voucher" && d.RelatedEntityId == id)
                .OrderByDescending(d => d.CreatedAt)
                .Select(d => new { d.Id, d.Title, d.FileName, d.FileSize, d.ContentType, createdAt = d.CreatedAt })
                .ToListAsync();
            return Ok(items);
        }

        private static readonly HashSet<string> VoucherAttachmentExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".pdf", ".png", ".jpg", ".jpeg", ".doc", ".docx", ".xls", ".xlsx", ".txt", ".csv", ".zip", ".rar"
        };

        /// <summary>افزودن پیوست به سند (ذخیره در بایگانی اسناد).</summary>
        [HttpPost("/api/vouchers/{id:int}/attachments")]
        [PermissionAuthorize("Archive.Create")]
        [RequestSizeLimit(20 * 1024 * 1024)]
        public async Task<IActionResult> UploadAttachment(int id, IFormFile file)
        {
            if (file == null || file.Length == 0)
                return BadRequest(new { message = "فایل انتخابی معتبر نیست." });

            if (file.Length > 20 * 1024 * 1024)
                return BadRequest(new { message = "حجم فایل بیشتر از حد مجاز (۲۰ مگابایت) است." });

            var extension = Path.GetExtension(file.FileName);
            if (string.IsNullOrWhiteSpace(extension) || !VoucherAttachmentExtensions.Contains(extension))
                return BadRequest(new { message = "پسوند فایل مجاز نیست." });

            var exists = await _context.VoucherHeaders.AsNoTracking().AnyAsync(v => v.Id == id);
            if (!exists) return NotFound(new { message = "سند یافت نشد." });

            var environment = HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>();
            var pathResolver = HttpContext.RequestServices.GetRequiredService<Services.Tenancy.ITenantPathResolver>();
            var archive = HttpContext.RequestServices.GetRequiredService<IWorkflowDbContext>();

            var storedFileName = $"{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
            var uploadRoot = pathResolver.GetArchiveRoot(Path.Combine(environment.ContentRootPath, "App_Data"));
            Directory.CreateDirectory(uploadRoot);
            await using (var stream = new FileStream(Path.Combine(uploadRoot, storedFileName), FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            var contentType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType;
            var item = new DocumentArchiveItem
            {
                Title = Path.GetFileName(file.FileName),
                Category = "Vouchers",
                AccessLevel = DocumentArchiveVisibilityLevels.Module,
                RelatedModule = "Finance",
                RelatedEntityType = "Voucher",
                RelatedEntityId = id,
                FileName = file.FileName,
                StoredFileName = storedFileName,
                RelativePath = pathResolver.GetTenantRelativePath("uploads", "archive", storedFileName),
                ContentType = contentType,
                FileSize = file.Length,
                IsPreviewable = contentType.StartsWith("image/") || contentType.StartsWith("text/") ||
                                contentType.Equals("application/pdf", StringComparison.OrdinalIgnoreCase),
                CreatedByUserId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty
            };
            archive.DocumentArchiveItems.Add(item);
            await archive.SaveChangesAsync();

            return Ok(new { id = item.Id, fileName = item.FileName, message = "پیوست با موفقیت ثبت شد." });
        }

        /// <summary>ابطال (حذف منطقی) سند غیرقطعی.</summary>
        [HttpPost("/api/vouchers/{id:int}/void")]
        [PermissionAuthorize("Finance.Delete")]
        public async Task<IActionResult> VoidVoucher(int id, [FromBody] VoucherActionRequest? request)
        {
            try
            {
                var voucher = await _ledgerService.VoidVoucherAsync(id, request?.Reason);
                return Ok(new { id = voucher.Id, status = voucher.Status.ToString(), message = $"سند {voucher.VoucherNumber} ابطال شد." });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        /// <summary>ثبت قطعی سند.</summary>
        [HttpPost("/api/vouchers/{id:int}/post")]
        [PermissionAuthorize("Finance.Edit")]
        public async Task<IActionResult> PostVoucher(int id)
        {
            try
            {
                var userName = CurrentUserName;
                var voucher = await _ledgerService.PostVoucherAsync(id, userName);
                return Ok(new { id = voucher.Id, status = voucher.Status.ToString(), message = $"سند {voucher.VoucherNumber} با موفقیت ثبت قطعی شد." });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        /// <summary>ایجاد کپی پیش‌نویس از سند انتخابی.</summary>
        [HttpPost("/api/vouchers/{id:int}/copy")]
        [PermissionAuthorize("Finance.Create")]
        public async Task<IActionResult> CopyVoucher(int id)
        {
            try
            {
                var userName = CurrentUserName;
                var voucher = await _ledgerService.CopyVoucherAsync(id, issuedBy: userName);
                return Ok(new { id = voucher.Id, voucherNo = voucher.VoucherNumber?.ToString() ?? voucher.SequenceNumber.ToString(), message = $"سند کپی شد. سند جدید: {voucher.SequenceNumber}" });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        /// <summary>ایجاد سند معکوس (بستانکار/بدهکار معکوس) برای سند ثبت‌شده.</summary>
        [HttpPost("/api/vouchers/{id:int}/reverse")]
        [PermissionAuthorize("Finance.Edit")]
        public async Task<IActionResult> ReverseVoucher(int id, [FromBody] VoucherReverseRequest? request)
        {
            try
            {
                var reversalDate = string.IsNullOrWhiteSpace(request?.ReversalDate)
                    ? DateTime.Today
                    : ParsePersianDateStrict(request.ReversalDate) ?? DateTime.Today;
                var voucher = await _ledgerService.ReverseVoucherAsync(id, request?.Reason, reversalDate);
                return Ok(new { id = voucher.Id, message = "سند معکوس با موفقیت ایجاد شد." });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        /// <summary>درخت کامل حساب‌ها (گروه → کل → معین) برای پنجره انتخاب حساب.</summary>
        [HttpGet("/api/vouchers/account-tree")]
        public async Task<IActionResult> GetAccountTree([FromQuery] string? q = null)
        {
            var term = NormalizeDigits(q ?? "").Trim();

            var query = _context.SubsidiaryAccounts
                .AsNoTracking()
                .Where(s => s.IsActive);

            if (!string.IsNullOrEmpty(term))
            {
                query = query.Where(s =>
                    s.Code.Contains(term) || s.Name.Contains(term) ||
                    s.GeneralAccount.Code.Contains(term) || s.GeneralAccount.Name.Contains(term) ||
                    s.GeneralAccount.AccountGroup.Code.Contains(term) || s.GeneralAccount.AccountGroup.Name.Contains(term));
            }

            var items = await query
                .OrderBy(s => s.GeneralAccount.AccountGroup.Code)
                .ThenBy(s => s.GeneralAccount.Code)
                .ThenBy(s => s.Code)
                .Take(5000)
                .Select(s => new
                {
                    id = s.Id,
                    code = s.Code,
                    name = s.Name,
                    generalCode = s.GeneralAccount.Code,
                    generalName = s.GeneralAccount.Name,
                    groupCode = s.GeneralAccount.AccountGroup.Code,
                    groupName = s.GeneralAccount.AccountGroup.Name
                })
                .ToListAsync();

            return Ok(items);
        }

        [HttpGet("/Finance/Vouchers")]
        public IActionResult Index()
        {
            return View("~/Views/Accounting/VoucherList.cshtml");
        }

        [HttpGet("/Finance/Vouchers/Create")]
        public async Task<IActionResult> Create()
        {
            await PopulateViewBagsAsync();
            return View("~/Views/Accounting/VoucherEdit.cshtml", null);
        }

        [HttpGet("/Finance/Vouchers/Edit/{id}")]
        public async Task<IActionResult> Edit(int id)
        {
            await PopulateViewBagsAsync();
            var voucher = await _context.VoucherHeaders
                .AsNoTracking()
                .Include(v => v.Lines.OrderBy(l => l.DisplayOrder))
                    .ThenInclude(l => l.SubsidiaryAccount)
                        .ThenInclude(s => s.GeneralAccount)
                            .ThenInclude(g => g.AccountGroup)
                .Include(v => v.Lines)
                    .ThenInclude(l => l.FloatingDetailAccount)
                .Include(v => v.JournalType)
                .FirstOrDefaultAsync(v => v.Id == id);

            if (voucher == null) return NotFound();

            return View("~/Views/Accounting/VoucherEdit.cshtml", voucher);
        }

        private async Task PopulateViewBagsAsync()
        {
            ViewBag.JournalTypes = await _context.Set<JournalType>()
                .AsNoTracking()
                .Where(j => j.IsActive)
                .OrderBy(j => j.Name)
                .Select(j => new { j.Id, j.Name, j.Code })
                .ToListAsync();

            ViewBag.FiscalYears = await _context.FiscalYears!
                .AsNoTracking()
                .Where(f => !f.IsClosed)
                .OrderByDescending(f => f.StartDate)
                .Select(f => new { f.Id, Name = f.YearName, f.StartDate, f.EndDate })
                .ToListAsync();
        }

        // ====== API Endpoints ======

        [HttpGet("/api/vouchers/list")]
        public async Task<IActionResult> GetList(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 25,
            [FromQuery] string? quickSearch = null,
            [FromQuery] string? voucherNo = null,
            [FromQuery] string? voucherDate = null,
            [FromQuery] string? status = null,
            [FromQuery] string? voucherType = null,
            [FromQuery] string? description = null,
            [FromQuery] string? referenceNo = null,
            [FromQuery] string? fromDate = null,
            [FromQuery] string? toDate = null,
            [FromQuery] string? dailyNo = null,
            [FromQuery] string? amount = null,
            [FromQuery] string? createdBy = null,
            [FromQuery] string? modifiedBy = null,
            [FromQuery] string? checkedBy = null)
        {
            try
            {
                var query = _context.VoucherHeaders
                    .AsNoTracking()
                    .Include(v => v.JournalType)
                    .Include(v => v.FiscalYear)
                    .AsQueryable();

                if (!string.IsNullOrWhiteSpace(voucherNo) && int.TryParse(NormalizeDigits(voucherNo), out var vn))
                    query = query.Where(v => v.VoucherNumber == vn);

                if (!string.IsNullOrWhiteSpace(fromDate))
                    query = query.Where(v => v.VoucherDate >= ParsePersianDate(fromDate));

                if (!string.IsNullOrWhiteSpace(toDate))
                    query = query.Where(v => v.VoucherDate <= ParsePersianDate(toDate));

                if (!string.IsNullOrWhiteSpace(status))
                {
                    var statusVal = ParseStatusFilter(status);
                    if (statusVal == null) return Ok(new { items = Array.Empty<object>(), totalCount = 0, page, pageSize });
                    query = query.Where(v => v.Status == statusVal.Value);
                }

                if (!string.IsNullOrWhiteSpace(voucherType))
                    query = query.Where(v => v.JournalType.Name.Contains(voucherType));

                if (!string.IsNullOrWhiteSpace(description))
                    query = query.Where(v => v.Description != null && v.Description.Contains(description));

                if (!string.IsNullOrWhiteSpace(referenceNo))
                    query = query.Where(v => v.Reference != null && v.Reference.Contains(NormalizeDigits(referenceNo)));

                if (!string.IsNullOrWhiteSpace(dailyNo) && int.TryParse(NormalizeDigits(dailyNo), out var dn))
                    query = query.Where(v => v.SequenceNumber == dn);

                if (!string.IsNullOrWhiteSpace(amount) &&
                    decimal.TryParse(NormalizeDigits(amount).Replace(",", ""), System.Globalization.NumberStyles.Any,
                        System.Globalization.CultureInfo.InvariantCulture, out var amt))
                    query = query.Where(v => v.TotalDebits == amt);

                if (!string.IsNullOrWhiteSpace(createdBy))
                    query = query.Where(v => v.IssuedBy != null && v.IssuedBy.Contains(createdBy));

                if (!string.IsNullOrWhiteSpace(modifiedBy))
                    query = query.Where(v => v.LastModifiedBy != null && v.LastModifiedBy.Contains(modifiedBy));

                // ستون «آخرین بررسی کننده» فعلاً داده‌ای ندارد؛ فیلتر روی آن همیشه خالی برمی‌گرداند.
                if (!string.IsNullOrWhiteSpace(checkedBy))
                    query = query.Where(v => false);

                // جستجوی سریع سراسری: شماره سند، شرح، صادرکننده، شماره عطف، نوع سند
                if (!string.IsNullOrWhiteSpace(quickSearch))
                {
                    var term = NormalizeDigits(quickSearch).Trim();
                    if (int.TryParse(term, out var quickNo))
                    {
                        query = query.Where(v => v.VoucherNumber == quickNo || v.SequenceNumber == quickNo ||
                            (v.Description != null && v.Description.Contains(term)) ||
                            (v.Reference != null && v.Reference.Contains(term)) ||
                            (v.IssuedBy != null && v.IssuedBy.Contains(term)) ||
                            v.JournalType.Name.Contains(term));
                    }
                    else
                    {
                        query = query.Where(v =>
                            (v.Description != null && v.Description.Contains(term)) ||
                            (v.Reference != null && v.Reference.Contains(term)) ||
                            (v.IssuedBy != null && v.IssuedBy.Contains(term)) ||
                            v.JournalType.Name.Contains(term));
                    }
                }

                var totalCount = await query.CountAsync();

                var rows = await query
                    .OrderByDescending(v => v.VoucherDate)
                    .ThenByDescending(v => v.SequenceNumber)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .Select(v => new
                    {
                        id = v.Id,
                        voucherNo = v.VoucherNumber.ToString() ?? v.SequenceNumber.ToString(),
                        voucherDateRaw = v.VoucherDate,
                        status = v.Status.ToString(),
                        voucherType = v.JournalType.Name,
                        description = v.Description ?? "",
                        referenceNo = v.Reference ?? "",
                        dailyNo = v.SequenceNumber,
                        totalAmount = v.TotalDebits,
                        createdBy = v.IssuedBy ?? "",
                        modifiedBy = v.LastModifiedBy ?? "",
                        checkedBy = ""
                    })
                    .ToListAsync();

                var items = rows.Select(v => new
                {
                    v.id,
                    v.voucherNo,
                    voucherDate = ToJalaliString(v.voucherDateRaw),
                    v.status,
                    v.voucherType,
                    v.description,
                    v.referenceNo,
                    v.dailyNo,
                    v.totalAmount,
                    v.createdBy,
                    v.modifiedBy,
                    v.checkedBy
                }).ToList();

                return Ok(new { items, totalCount, page, pageSize });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = ex.Message, detail = ex.InnerException?.Message });
            }
        }

        private static VoucherStatus? ParseStatusFilter(string status)
        {
            var normalized = NormalizeDigits(status).Trim();
            if (int.TryParse(normalized, out var numeric))
            {
                return Enum.IsDefined(typeof(VoucherStatus), numeric) ? (VoucherStatus)numeric : null;
            }

            var persian = new Dictionary<string, VoucherStatus>(StringComparer.OrdinalIgnoreCase)
            {
                ["موقت"] = VoucherStatus.Draft, ["پیش‌نویس"] = VoucherStatus.Draft, ["draft"] = VoucherStatus.Draft,
                ["بررسی شده"] = VoucherStatus.Reviewed, ["reviewed"] = VoucherStatus.Reviewed,
                ["تأیید"] = VoucherStatus.Approved, ["تایید"] = VoucherStatus.Approved, ["تایید شده"] = VoucherStatus.Approved, ["approved"] = VoucherStatus.Approved,
                ["قطعی"] = VoucherStatus.Permanent, ["permanent"] = VoucherStatus.Permanent,
                ["ثبت شده"] = VoucherStatus.Posted, ["posted"] = VoucherStatus.Posted,
                ["برگشت"] = VoucherStatus.Reversed, ["reversed"] = VoucherStatus.Reversed,
                ["لغو شده"] = VoucherStatus.Cancelled, ["ابطال"] = VoucherStatus.Cancelled, ["cancelled"] = VoucherStatus.Cancelled,
                ["رد"] = VoucherStatus.Rejected, ["rejected"] = VoucherStatus.Rejected
            };
            return persian.TryGetValue(normalized, out var mapped) ? mapped : null;
        }

        [HttpGet("/api/vouchers/subsidiaries")]
        public async Task<IActionResult> GetSubsidiaries([FromQuery] string? q)
        {
            var query = _context.SubsidiaryAccounts
                .AsNoTracking()
                .Include(s => s.GeneralAccount)
                .ThenInclude(g => g.AccountGroup)
                .Where(s => s.IsActive);

            if (!string.IsNullOrWhiteSpace(q))
                query = query.Where(s => s.Code.Contains(q) || s.Name.Contains(q));

            var items = await query
                .OrderBy(s => s.Code)
                .Take(50)
                .Select(s => new
                {
                    id = s.Id,
                    code = s.Code,
                    name = s.Name,
                    generalCode = s.GeneralAccount.Code,
                    generalName = s.GeneralAccount.Name,
                    groupCode = s.GeneralAccount.AccountGroup.Code,
                    groupName = s.GeneralAccount.AccountGroup.Name,
                    nature = s.Nature.ToString()
                })
                .ToListAsync();

            return Ok(items);
        }

        [HttpGet("/api/vouchers/floating-details")]
        public async Task<IActionResult> GetFloatingDetails([FromQuery] int? subsidiaryId, [FromQuery] string? q)
        {
            var query = _context.FloatingDetailAccounts
                .AsNoTracking()
                .Where(f => f.IsActive);

            if (subsidiaryId.HasValue)
                query = query.Where(f =>
                    f.SubsidiaryAccountLinks.Any(l => l.SubsidiaryAccountId == subsidiaryId.Value));

            if (!string.IsNullOrWhiteSpace(q))
                query = query.Where(f => f.Code.Contains(q) || f.Name.Contains(q));

            var items = await query
                .OrderBy(f => f.Code)
                .Take(50)
                .Select(f => new
                {
                    id = f.Id,
                    code = f.Code,
                    name = f.Name,
                    type = f.Type.ToString()
                })
                .ToListAsync();

            return Ok(items);
        }

        [HttpGet("/api/vouchers/defaults")]
        public async Task<IActionResult> GetDefaults()
        {
            var userName = User.FindFirstValue(ClaimTypes.Name)
                ?? User.FindFirstValue("name")
                ?? "کاربر";

            var nextSeq = (await _context.VoucherHeaders.MaxAsync(v => (int?)v.SequenceNumber) ?? 0) + 1;

            var calendar = new System.Globalization.PersianCalendar();
            var today = DateTime.Today;
            var todayJalali = $"{calendar.GetYear(today):0000}/{calendar.GetMonth(today):00}/{calendar.GetDayOfMonth(today):00}";

            return Ok(new
            {
                issuer = userName,
                todayJalali,
                nextDailyNo = nextSeq,
                documentNo = (string?)null
            });
        }

        [HttpGet("/api/vouchers/journal-types")]
        public async Task<IActionResult> GetJournalTypes()
        {
            var items = await _context.Set<JournalType>()
                .AsNoTracking()
                .Where(j => j.IsActive)
                .OrderBy(j => j.Name)
                .Select(j => new { id = j.Id, name = j.Name, code = j.Code ?? "" })
                .ToListAsync();

            return Ok(items);
        }

        [HttpGet("/api/vouchers/fiscal-years")]
        public async Task<IActionResult> GetFiscalYears()
        {
            var items = await _context.FiscalYears!
                .AsNoTracking()
                .Where(f => !f.IsClosed)
                .OrderByDescending(f => f.StartDate)
                .Select(f => new { id = f.Id, name = f.YearName, startDate = f.StartDate, endDate = f.EndDate })
                .ToListAsync();

            return Ok(items);
        }

        /// <summary>
        /// Creates a new voucher. Editing an existing voucher must use PUT /api/vouchers/{id}.
        /// </summary>
        [HttpPost("/api/vouchers/save")]
        [PermissionAuthorize("Finance.Create")]
        public async Task<IActionResult> Save([FromBody] SaveVoucherRequest request)
        {
            try
            {
                if (request.Lines == null || request.Lines.Count < 2)
                    return BadRequest(new { message = "سند باید حداقل دو سطر داشته باشد." });

                var conflictingLine = request.Lines.FirstOrDefault(l => l.DebitAmount > 0 && l.CreditAmount > 0);
                if (conflictingLine != null)
                    return BadRequest(new { message = "هر سطر فقط باید بدهکار یا بستانکار باشد." });

                if (request.Lines.Any(l => l.SubsidiaryAccountId <= 0))
                    return BadRequest(new { message = "کد معین برای تمام سطرها الزامی است." });

                var model = BuildManualVoucherModel(request, out var dateError);
                if (dateError != null)
                    return BadRequest(new { message = dateError });

                var userName = CurrentUserName;
                var voucher = await _ledgerService.CreateManualVoucherAsync(model, userName);

                return Ok(new
                {
                    id = voucher.Id,
                    voucherNo = voucher.VoucherNumber?.ToString() ?? voucher.SequenceNumber.ToString(),
                    message = "سند با موفقیت ثبت شد."
                });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "خطای غیرمنتظره در ذخیره سند.", detail = ex.Message });
            }
        }

        /// <summary>
        /// Updates an existing voucher in place (same Id, same sequence number).
        /// Posted/Permanent vouchers are rejected; fiscal-year moves are rejected.
        /// </summary>
        [HttpPut("/api/vouchers/{id:int}")]
        [PermissionAuthorize("Finance.Edit")]
        public async Task<IActionResult> Update(int id, [FromBody] SaveVoucherRequest request)
        {
            try
            {
                if (request.Lines == null || request.Lines.Count < 2)
                    return BadRequest(new { message = "سند باید حداقل دو سطر داشته باشد." });

                var conflictingLine = request.Lines.FirstOrDefault(l => l.DebitAmount > 0 && l.CreditAmount > 0);
                if (conflictingLine != null)
                    return BadRequest(new { message = "هر سطر فقط باید بدهکار یا بستانکار باشد." });

                if (request.Lines.Any(l => l.SubsidiaryAccountId <= 0))
                    return BadRequest(new { message = "کد معین برای تمام سطرها الزامی است." });

                var createModel = BuildManualVoucherModel(request, out var dateError);
                if (dateError != null)
                    return BadRequest(new { message = dateError });

                var userName = CurrentUserName;
                var updateModel = new SimpleVoucherUpdateVM
                {
                    VoucherDate = createModel.VoucherDate,
                    JournalTypeId = createModel.JournalTypeId,
                    Description = createModel.Description,
                    Reference = request.ReferenceNo,
                    Lines = createModel.Lines
                };
                var voucher = await _ledgerService.UpdateManualVoucherAsync(id, updateModel, userName);

                return Ok(new
                {
                    id = voucher.Id,
                    voucherNo = voucher.VoucherNumber?.ToString() ?? voucher.SequenceNumber.ToString(),
                    message = "سند با موفقیت به‌روزرسانی شد."
                });
            }
            catch (KeyNotFoundException)
            {
                return NotFound(new { message = "سند یافت نشد." });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "خطای غیرمنتظره در به‌روزرسانی سند.", detail = ex.Message });
            }
        }

        private static SimpleVoucherCreateVM BuildManualVoucherModel(SaveVoucherRequest request, out string? dateError)
        {
            dateError = null;
            var voucherDate = DateTime.Today;
            if (!string.IsNullOrWhiteSpace(request.VoucherDate))
            {
                var parsed = ParsePersianDateStrict(request.VoucherDate);
                if (parsed == null)
                {
                    dateError = "تاریخ سند معتبر نیست. قالب صحیح: YYYY/MM/DD (شمسی).";
                    return new SimpleVoucherCreateVM();
                }
                voucherDate = parsed.Value;
            }

            return new SimpleVoucherCreateVM
            {
                VoucherDate = voucherDate,
                JournalTypeId = request.JournalTypeId,
                Description = request.Description ?? string.Empty,
                Lines = request.Lines.Select(l => new SimpleVoucherLineVM
                {
                    SubsidiaryAccountId = l.SubsidiaryAccountId,
                    FloatingDetailAccountId = l.FloatingDetailAccountId,
                    DebitAmount = l.DebitAmount,
                    CreditAmount = l.CreditAmount,
                    Narration = l.Narration
                }).ToList()
            };
        }

        private string CurrentUserName =>
            User.FindFirstValue(ClaimTypes.Name) ?? User.FindFirstValue("name") ?? "کاربر";

        [HttpGet("/api/vouchers/{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            var voucher = await _context.VoucherHeaders
                .AsNoTracking()
                .Include(v => v.JournalType)
                .Include(v => v.FiscalYear)
                .Include(v => v.Lines.OrderBy(l => l.DisplayOrder))
                    .ThenInclude(l => l.SubsidiaryAccount)
                        .ThenInclude(s => s.GeneralAccount)
                            .ThenInclude(g => g.AccountGroup)
                .Include(v => v.Lines)
                    .ThenInclude(l => l.FloatingDetailAccount)
                .FirstOrDefaultAsync(v => v.Id == id);

            if (voucher == null) return NotFound(new { message = "سند یافت نشد." });

            var result = new
            {
                id = voucher.Id,
                voucherNo = voucher.VoucherNumber.ToString() ?? "",
                // Jalali calendar: the voucher screen treats dates as Shamsi.
                voucherDate = ToJalaliString(voucher.VoucherDate),
                status = voucher.Status.ToString(),
                postingStatus = voucher.PostingStatus,
                journalTypeId = voucher.JournalTypeId,
                journalTypeName = voucher.JournalType?.Name ?? "",
                fiscalYearId = voucher.FiscalYearId,
                fiscalYearName = voucher.FiscalYear?.YearName ?? "",
                description = voucher.Description ?? "",
                referenceNo = voucher.Reference ?? "",
                sequenceNumber = voucher.SequenceNumber,
                totalDebits = voucher.TotalDebits,
                totalCredits = voucher.TotalCredits,
                issuedBy = voucher.IssuedBy ?? "",
                statusText = StatusTextFa(voucher.Status),
                isReversed = voucher.Status == VoucherStatus.Reversed ||
                             await _context.VoucherHeaders.AsNoTracking().AnyAsync(r => r.ReversalOfVoucherHeaderId == voucher.Id),
                isEditable = (voucher.Status is VoucherStatus.Draft or VoucherStatus.Reviewed or VoucherStatus.Approved)
                             && voucher.PostingStatus != PostingStatus.Posted,
                lastModifiedBy = voucher.LastModifiedBy ?? "",
                lines = voucher.Lines.Select(l => new
                {
                    id = l.Id,
                    subsidiaryAccountId = l.SubsidiaryAccountId,
                    subsidiaryCode = l.SubsidiaryAccount != null ? l.SubsidiaryAccount.Code : "",
                    subsidiaryName = l.SubsidiaryAccount != null ? l.SubsidiaryAccount.Name : "",
                    generalCode = l.SubsidiaryAccount != null && l.SubsidiaryAccount.GeneralAccount != null ? l.SubsidiaryAccount.GeneralAccount.Code : "",
                    generalName = l.SubsidiaryAccount != null && l.SubsidiaryAccount.GeneralAccount != null ? l.SubsidiaryAccount.GeneralAccount.Name : "",
                    groupCode = l.SubsidiaryAccount != null && l.SubsidiaryAccount.GeneralAccount != null && l.SubsidiaryAccount.GeneralAccount.AccountGroup != null ? l.SubsidiaryAccount.GeneralAccount.AccountGroup.Code : "",
                    groupName = l.SubsidiaryAccount != null && l.SubsidiaryAccount.GeneralAccount != null && l.SubsidiaryAccount.GeneralAccount.AccountGroup != null ? l.SubsidiaryAccount.GeneralAccount.AccountGroup.Name : "",
                    floatingDetailAccountId = l.FloatingDetailAccountId,
                    floatingCode = l.FloatingDetailAccount != null ? l.FloatingDetailAccount.Code : "",
                    floatingName = l.FloatingDetailAccount != null ? l.FloatingDetailAccount.Name : "",
                    debitAmount = l.DebitAmount,
                    creditAmount = l.CreditAmount,
                    narration = l.Narration ?? "",
                    displayOrder = l.DisplayOrder
                }).ToList()
            };

            return Ok(result);
        }

        private static string StatusTextFa(VoucherStatus status) => status switch
        {
            VoucherStatus.Draft => "موقت",
            VoucherStatus.Reviewed => "بررسی شده",
            VoucherStatus.Approved => "تأیید شده",
            VoucherStatus.Permanent => "قطعی",
            VoucherStatus.Posted => "ثبت شده",
            VoucherStatus.Reversed => "برگشت خورده",
            VoucherStatus.Cancelled => "ابطال شده",
            VoucherStatus.Rejected => "رد شده",
            _ => status.ToString()
        };

        private static DateTime? ParsePersianDateStrict(string persianDate)
        {
            var normalized = NormalizeDigits(persianDate).Trim();
            var parts = normalized.Split('/');
            if (parts.Length != 3) return null;

            if (!int.TryParse(parts[0], out var y) ||
                !int.TryParse(parts[1], out var m) ||
                !int.TryParse(parts[2], out var d))
            {
                return null;
            }

            if (y is < 1200 or > 1700 || m is < 1 or > 12 || d is < 1 or > 31)
            {
                return null;
            }

            try
            {
                var calendar = new System.Globalization.PersianCalendar();
                var result = calendar.ToDateTime(y, m, d, 0, 0, 0, 0);
                // Round-trip guard rejects impossible dates such as 1403/12/30 in non-leap years.
                if (calendar.GetYear(result) != y || calendar.GetMonth(result) != m || calendar.GetDayOfMonth(result) != d)
                {
                    return null;
                }
                return result;
            }
            catch
            {
                return null;
            }
        }

        private static string NormalizeDigits(string value)
        {
            var map = new (char Persian, char Latin)[]
            {
                ('۰', '0'), ('۱', '1'), ('۲', '2'), ('۳', '3'), ('۴', '4'),
                ('۵', '5'), ('۶', '6'), ('۷', '7'), ('۸', '8'), ('۹', '9'),
                ('٠', '0'), ('١', '1'), ('٢', '2'), ('٣', '3'), ('٤', '4'),
                ('٥', '5'), ('٦', '6'), ('٧', '7'), ('٨', '8'), ('٩', '9')
            };
            foreach (var (persian, latin) in map)
            {
                value = value.Replace(persian, latin);
            }
            return value;
        }

        private DateTime ParsePersianDate(string persianDate)
        {
            return ParsePersianDateStrict(persianDate) ?? DateTime.Today;
        }

        private static string ToJalaliString(DateTime gregorianDate)
        {
            var calendar = new System.Globalization.PersianCalendar();
            return string.Format("{0:0000}/{1:00}/{2:00}",
                calendar.GetYear(gregorianDate),
                calendar.GetMonth(gregorianDate),
                calendar.GetDayOfMonth(gregorianDate));
        }
    }

    public class SaveVoucherRequest
    {
        public List<VoucherLineRequest> Lines { get; set; } = new();
        public string? VoucherDate { get; set; }
        public int JournalTypeId { get; set; }
        public int FiscalYearId { get; set; }
        public string? Description { get; set; }
        public string? ReferenceNo { get; set; }
    }

    public class VoucherLineRequest
    {
        public int SubsidiaryAccountId { get; set; }
        public Guid? FloatingDetailAccountId { get; set; }
        public decimal DebitAmount { get; set; }
        public decimal CreditAmount { get; set; }
        public string? Narration { get; set; }
        public int DisplayOrder { get; set; }
    }

    public class VoucherReverseRequest
    {
        public string? Reason { get; set; }
        public string? ReversalDate { get; set; }
    }
}