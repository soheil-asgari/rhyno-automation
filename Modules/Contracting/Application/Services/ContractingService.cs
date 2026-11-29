using Microsoft.EntityFrameworkCore;
using OfficeAutomation.Modules.Contracting.Application.DTOs;
using OfficeAutomation.Modules.Contracting.Domain.Entities;
using OfficeAutomation.Modules.Contracting.Domain.Enums;
using OfficeAutomation.Modules.Contracting.Infrastructure.Persistence;
using OfficeAutomation.Modules.Contracting.Infrastructure.Rahkaran;

namespace OfficeAutomation.Modules.Contracting.Application.Services;

/// <summary>
/// پیاده‌سازی سرویس جامع مدیریت پیمان، شرایط عمومی نشریه ۴۳۱۱، الحاقیه‌ها، تضامین و داشبورد
/// </summary>
public class ContractingService : IContractingService
{
    private readonly ContractingDbContext _context;
    private readonly IContractingCalculationService _calculationService;
    private readonly IContractInsuranceCreditService _creditService;
    private readonly IRahkaranProgressStatementSyncService? _syncService;
    private readonly IContractingAlertEvaluatorService? _alertEvaluatorService;

    public ContractingService(
        ContractingDbContext context,
        IContractingCalculationService calculationService,
        IContractInsuranceCreditService creditService)
        : this(context, calculationService, creditService, null, null)
    {
    }

    public ContractingService(
        ContractingDbContext context,
        IContractingCalculationService calculationService,
        IContractInsuranceCreditService creditService,
        IRahkaranProgressStatementSyncService? syncService,
        IContractingAlertEvaluatorService? alertEvaluatorService = null)
    {
        _context = context;
        _calculationService = calculationService;
        _creditService = creditService;
        _syncService = syncService;
        _alertEvaluatorService = alertEvaluatorService;
    }

    // ── ۱. قراردادهای ساختمانی ──────────────────────────────────────────────

    public async Task<List<ContractListItemDto>> GetContractsAsync(
        ContractFilterDto? filter = null,
        CancellationToken cancellationToken = default)
    {
        var query = _context.ConstructionContracts
            .AsNoTracking()
            .Where(c => !c.IsDeleted)
            .Include(c => c.InsuranceEntries)
            .AsQueryable();

        if (filter != null)
        {
            if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
            {
                var term = filter.SearchTerm.Trim();
                query = query.Where(c => c.ContractNumber.Contains(term)
                                      || c.Title.Contains(term)
                                      || c.ProjectName.Contains(term)
                                      || c.EmployerName.Contains(term)
                                      || c.WorkshopCode.Contains(term)
                                      || c.ContractRowCode.Contains(term));
            }

            if (filter.Status.HasValue)
            {
                query = query.Where(c => c.Status == filter.Status.Value);
            }

            if (!string.IsNullOrWhiteSpace(filter.WorkshopCode))
            {
                query = query.Where(c => c.WorkshopCode == filter.WorkshopCode.Trim());
            }

            if (!string.IsNullOrWhiteSpace(filter.ContractRowCode))
            {
                query = query.Where(c => c.ContractRowCode == filter.ContractRowCode.Trim());
            }

            if (filter.EmployerId.HasValue)
            {
                query = query.Where(c => c.EmployerId == filter.EmployerId.Value);
            }

            if (!string.IsNullOrWhiteSpace(filter.EmployerName))
            {
                query = query.Where(c => c.EmployerName.Contains(filter.EmployerName.Trim()));
            }
        }

        var contracts = await query
            .OrderByDescending(c => c.Id)
            .ToListAsync(cancellationToken);

        var list = new List<ContractListItemDto>();
        var now = DateTime.UtcNow.Date;

        foreach (var c in contracts)
        {
            var totalUsed = c.InsuranceEntries.Sum(e => e.DeclaredInsuranceAmount);
            var remaining = c.TotalInsuranceCeilingAmount - totalUsed;
            var usagePercent = c.TotalInsuranceCeilingAmount > 0
                ? Math.Round((totalUsed / c.TotalInsuranceCeilingAmount) * 100m, 2, MidpointRounding.AwayFromZero)
                : 0m;

            var effectiveEnd = c.EffectiveEndDate ?? c.InitialEndDate;
            var remainingDays = effectiveEnd.HasValue ? (int)(effectiveEnd.Value.Date - now).TotalDays : 0;

            var healthStatus = usagePercent switch
            {
                > 100m => ContractCreditHealthStatus.Overrun,
                >= 90m => ContractCreditHealthStatus.Critical,
                >= 75m => ContractCreditHealthStatus.Warning,
                _ => ContractCreditHealthStatus.Healthy
            };

            var timeHealthStatus = remainingDays switch
            {
                <= 0 => ContractTimeHealthStatus.Expired,
                <= 10 => ContractTimeHealthStatus.Critical,
                <= 30 => ContractTimeHealthStatus.Warning,
                _ => ContractTimeHealthStatus.Healthy
            };

            if (filter?.InsuranceHealth.HasValue == true && healthStatus != filter.InsuranceHealth.Value)
            {
                continue;
            }

            list.Add(new ContractListItemDto
            {
                Id = c.Id,
                ContractNumber = c.ContractNumber,
                Title = c.Title,
                ProjectName = c.ProjectName,
                EmployerName = c.EmployerName,
                WorkshopCode = c.WorkshopCode,
                ContractRowCode = c.ContractRowCode,
                Status = c.Status,
                InitialContractAmount = c.InitialContractAmount,
                ApprovedAmendmentsDelta = c.ApprovedAmendmentsDelta,
                EffectiveContractAmount = c.EffectiveContractAmount,
                TotalInsuranceCeilingAmount = c.TotalInsuranceCeilingAmount,
                TotalUsedInsurance = totalUsed,
                RemainingInsuranceCredit = remaining,
                InsuranceUsagePercent = usagePercent,
                HealthStatus = healthStatus,
                TimeHealthStatus = timeHealthStatus,
                IsOverrun = totalUsed > c.TotalInsuranceCeilingAmount,
                EffectiveEndDate = effectiveEnd,
                RemainingDays = remainingDays,
                HasArticle38Clearance = c.HasArticle38Clearance
            });
        }

        return list;
    }

    public async Task<ContractDetailDto?> GetContractByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var contract = await _context.ConstructionContracts
            .AsNoTracking()
            .Include(c => c.Clauses.OrderBy(cl => cl.SortOrder))
            .Include(c => c.Amendments.OrderByDescending(a => a.SignDate))
            .Include(c => c.GuaranteeItems.OrderBy(g => g.ExpiryDate))
            .Include(c => c.ProgressStatements.OrderBy(p => p.StatementDate))
            .FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted, cancellationToken);

        if (contract == null)
        {
            return null;
        }

        var creditSummary = await _creditService.GetCreditSummaryAsync(id, cancellationToken);

        return new ContractDetailDto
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
            LandHandoverDate = contract.LandHandoverDate,
            InitialEndDate = contract.InitialEndDate,
            EffectiveEndDate = contract.EffectiveEndDate,
            InitialDurationDays = contract.InitialDurationDays,
            InitialContractAmount = contract.InitialContractAmount,
            ApprovedAmendmentsDelta = contract.ApprovedAmendmentsDelta,
            EffectiveContractAmount = contract.EffectiveContractAmount,
            InsuranceType = contract.InsuranceType,
            ContractorInsuranceRate = contract.ContractorInsuranceRate,
            EmployerInsuranceRate = contract.EmployerInsuranceRate,
            TotalInsuranceRate = contract.TotalInsuranceRate,
            GoodPerformanceRetentionRate = contract.GoodPerformanceRetentionRate,
            VatRate = contract.VatRate,
            AdvancePaymentRate = contract.AdvancePaymentRate,
            AdvancePaymentAmount = contract.AdvancePaymentAmount,
            ContractorInsuranceAmount = contract.ContractorInsuranceAmount,
            EmployerInsuranceAmount = contract.EmployerInsuranceAmount,
            TotalInsuranceCeilingAmount = contract.TotalInsuranceCeilingAmount,
            GoodPerformanceRetentionAmount = contract.GoodPerformanceRetentionAmount,
            VatAmount = contract.VatAmount,
            TotalAmountWithVat = contract.TotalAmountWithVat,
            HasArticle38Clearance = contract.HasArticle38Clearance,
            ClearanceNumber = contract.ClearanceNumber,
            ClearanceDate = contract.ClearanceDate,
            Notes = contract.Notes,
            InsuranceCreditSummary = creditSummary,
            Clauses = contract.Clauses.Select(cl => new ContractClauseDto
            {
                Id = cl.Id,
                ConstructionContractId = cl.ConstructionContractId,
                ClauseNumber = cl.ClauseNumber,
                Title = cl.Title,
                Category = cl.Category,
                FullText = cl.FullText,
                ObligationOwner = cl.ObligationOwner,
                DueDate = cl.DueDate,
                Status = cl.Status,
                ComplianceNotes = cl.ComplianceNotes,
                SortOrder = cl.SortOrder
            }).ToList(),
            Amendments = contract.Amendments.Select(a => new ContractAmendmentDto
            {
                Id = a.Id,
                ConstructionContractId = a.ConstructionContractId,
                AmendmentNumber = a.AmendmentNumber,
                Title = a.Title,
                Type = a.Type,
                SignDate = a.SignDate,
                AmountDelta = a.AmountDelta,
                DurationDeltaDays = a.DurationDeltaDays,
                NewEffectiveEndDate = a.NewEffectiveEndDate,
                IsApproved = a.IsApproved,
                AttachmentPath = a.AttachmentPath,
                Description = a.Description
            }).ToList(),
            Guarantees = contract.GuaranteeItems.Select(g => new ContractGuaranteeDto
            {
                Id = g.Id,
                ConstructionContractId = g.ConstructionContractId,
                GuaranteeType = g.GuaranteeType,
                BankName = g.BankName,
                GuaranteeNumber = g.GuaranteeNumber,
                Amount = g.Amount,
                IssueDate = g.IssueDate,
                ExpiryDate = g.ExpiryDate,
                Status = g.Status,
                AttachmentPath = g.AttachmentPath,
                Notes = g.Notes
            }).ToList(),
            ProgressStatements = contract.ProgressStatements.Select(p => new ContractProgressStatementDto
            {
                Id = p.Id,
                ConstructionContractId = p.ConstructionContractId,
                SourceSystem = p.SourceSystem,
                ExternalStatementId = p.ExternalStatementId,
                StatementNumber = p.StatementNumber,
                StatementType = p.StatementType,
                StatementDate = p.StatementDate,
                GrossCumulativeAmount = p.GrossCumulativeAmount,
                CurrentPeriodGrossAmount = p.CurrentPeriodGrossAmount,
                ApprovedAmount = p.ApprovedAmount,
                RetentionDeductionAmount = p.RetentionDeductionAmount,
                EmployerInsuranceWithheldAmount = p.EmployerInsuranceWithheldAmount,
                AdvanceAmortizationAmount = p.AdvanceAmortizationAmount,
                TaxOrOtherDeductions = p.TaxOrOtherDeductions,
                VatAmount = p.VatAmount,
                NetPayableAmount = p.NetPayableAmount,
                RahkaranVoucherNumber = p.RahkaranVoucherNumber,
                RahkaranVoucherDate = p.RahkaranVoucherDate,
                HasDiscrepancy = p.HasDiscrepancy,
                DiscrepancyNotes = p.DiscrepancyNotes,
                LastSyncedAtUtc = p.LastSyncedAtUtc,
                CreatedAtUtc = p.CreatedAtUtc
            }).ToList()
        };
    }

    public async Task<ConstructionContract> CreateContractAsync(
        CreateContractDto dto,
        CancellationToken cancellationToken = default)
    {
        // اگر تاریخ پایان اولیه خالی ولی مدت اولیه موجود است، آن را از تاریخ شروع بساز.
        if (!dto.InitialEndDate.HasValue && dto.InitialDurationDays.HasValue && dto.InitialDurationDays.Value > 0)
        {
            var startBase = dto.SignDate ?? dto.LandHandoverDate;
            if (startBase.HasValue)
            {
                dto.InitialEndDate = startBase.Value.AddDays(dto.InitialDurationDays.Value);
            }
        }

        var contract = new ConstructionContract
        {
            ContractNumber = dto.ContractNumber,
            Title = dto.Title,
            ProjectName = dto.ProjectName,
            ProjectLocation = dto.ProjectLocation,
            EmployerId = dto.EmployerId,
            EmployerName = dto.EmployerName,
            EmployerNationalId = dto.EmployerNationalId,
            WorkshopCode = dto.WorkshopCode,
            ContractRowCode = dto.ContractRowCode,
            RahkaranDetailCode = dto.RahkaranDetailCode,
            RahkaranContractCode = dto.RahkaranContractCode,
            Status = dto.Status,
            SignDate = dto.SignDate,
            LandHandoverDate = dto.LandHandoverDate,
            InitialEndDate = dto.InitialEndDate,
            EffectiveEndDate = dto.InitialEndDate,
            InitialDurationDays = dto.InitialDurationDays,
            InitialContractAmount = dto.InitialContractAmount,
            ApprovedAmendmentsDelta = 0m,
            EffectiveContractAmount = dto.InitialContractAmount,
            InsuranceType = dto.InsuranceType,
            ContractorInsuranceRate = dto.ContractorInsuranceRate ?? 1.600m,
            EmployerInsuranceRate = dto.EmployerInsuranceRate ?? 5.000m,
            GoodPerformanceRetentionRate = dto.GoodPerformanceRetentionRate ?? 10.000m,
            VatRate = dto.VatRate ?? 10.000m,
            AdvancePaymentRate = dto.AdvancePaymentRate ?? 0.000m,
            AdvancePaymentAmount = dto.AdvancePaymentAmount,
            Notes = dto.Notes,
            CreatedByUserId = dto.CreatedByUserId,
            CreatedAtUtc = DateTime.UtcNow
        };

        _calculationService.ApplyFinancialsToContract(contract);

        await _context.ConstructionContracts.AddAsync(contract, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        return contract;
    }

    public async Task<ConstructionContract> UpdateContractAsync(
        UpdateContractDto dto,
        CancellationToken cancellationToken = default)
    {
        var contract = await _context.ConstructionContracts
            .Include(c => c.Amendments)
            .FirstOrDefaultAsync(c => c.Id == dto.Id && !c.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"قرارداد با شناسه {dto.Id} یافت نشد.");

        // هم‌ترازی تاریخ پایان اولیه با مدت اولیه (مشابه Create).
        if (!dto.InitialEndDate.HasValue && dto.InitialDurationDays.HasValue && dto.InitialDurationDays.Value > 0)
        {
            var startBase = dto.SignDate ?? dto.LandHandoverDate;
            if (startBase.HasValue)
            {
                dto.InitialEndDate = startBase.Value.AddDays(dto.InitialDurationDays.Value);
            }
        }

        contract.ContractNumber = dto.ContractNumber;
        contract.Title = dto.Title;
        contract.ProjectName = dto.ProjectName;
        contract.ProjectLocation = dto.ProjectLocation;
        contract.EmployerId = dto.EmployerId;
        contract.EmployerName = dto.EmployerName;
        contract.EmployerNationalId = dto.EmployerNationalId;
        contract.WorkshopCode = dto.WorkshopCode;
        contract.ContractRowCode = dto.ContractRowCode;
        contract.RahkaranDetailCode = dto.RahkaranDetailCode;
        contract.RahkaranContractCode = dto.RahkaranContractCode;
        contract.Status = dto.Status;
        contract.SignDate = dto.SignDate;
        contract.LandHandoverDate = dto.LandHandoverDate;
        contract.InitialEndDate = dto.InitialEndDate;
        contract.InitialDurationDays = dto.InitialDurationDays;
        contract.InitialContractAmount = dto.InitialContractAmount;
        contract.InsuranceType = dto.InsuranceType;

        if (dto.ContractorInsuranceRate.HasValue) contract.ContractorInsuranceRate = dto.ContractorInsuranceRate.Value;
        if (dto.EmployerInsuranceRate.HasValue) contract.EmployerInsuranceRate = dto.EmployerInsuranceRate.Value;
        if (dto.GoodPerformanceRetentionRate.HasValue) contract.GoodPerformanceRetentionRate = dto.GoodPerformanceRetentionRate.Value;
        if (dto.VatRate.HasValue) contract.VatRate = dto.VatRate.Value;
        if (dto.AdvancePaymentRate.HasValue) contract.AdvancePaymentRate = dto.AdvancePaymentRate.Value;
        contract.AdvancePaymentAmount = dto.AdvancePaymentAmount;
        contract.HasArticle38Clearance = dto.HasArticle38Clearance;
        contract.ClearanceNumber = dto.ClearanceNumber;
        contract.ClearanceDate = dto.ClearanceDate;
        contract.Notes = dto.Notes;
        contract.UpdatedAtUtc = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        // بازنگری و محاسبه مجدد مبالغ موثر و الحاقیه‌ها
        await _calculationService.RecalculateContractFinancialsAsync(contract.Id, cancellationToken);

        return contract;
    }

    public async Task<bool> DeleteContractAsync(int id, CancellationToken cancellationToken = default)
    {
        var contract = await _context.ConstructionContracts.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (contract == null)
        {
            return false;
        }

        contract.IsDeleted = true;
        contract.UpdatedAtUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    // ── ۲. مواد و شرایط پیمان (شامل ورود دسته‌ای نشریه ۴۳۱۱) ───────────────────

    public async Task<List<ContractClauseDto>> GetClausesAsync(int contractId, CancellationToken cancellationToken = default)
    {
        return await _context.ConstructionContractClauses
            .AsNoTracking()
            .Where(cl => cl.ConstructionContractId == contractId)
            .OrderBy(cl => cl.SortOrder)
            .Select(cl => new ContractClauseDto
            {
                Id = cl.Id,
                ConstructionContractId = cl.ConstructionContractId,
                ClauseNumber = cl.ClauseNumber,
                Title = cl.Title,
                Category = cl.Category,
                FullText = cl.FullText,
                ObligationOwner = cl.ObligationOwner,
                DueDate = cl.DueDate,
                Status = cl.Status,
                ComplianceNotes = cl.ComplianceNotes,
                SortOrder = cl.SortOrder
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<ConstructionContractClause> AddClauseAsync(CreateClauseDto dto, CancellationToken cancellationToken = default)
    {
        var clause = new ConstructionContractClause
        {
            ConstructionContractId = dto.ConstructionContractId,
            ClauseNumber = dto.ClauseNumber,
            Title = dto.Title,
            Category = dto.Category,
            FullText = dto.FullText,
            ObligationOwner = dto.ObligationOwner,
            DueDate = dto.DueDate,
            Status = dto.Status,
            ComplianceNotes = dto.ComplianceNotes,
            SortOrder = dto.SortOrder
        };

        await _context.ConstructionContractClauses.AddAsync(clause, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        return clause;
    }

    public async Task<ConstructionContractClause> UpdateClauseAsync(UpdateClauseDto dto, CancellationToken cancellationToken = default)
    {
        var clause = await _context.ConstructionContractClauses.FirstOrDefaultAsync(cl => cl.Id == dto.Id, cancellationToken)
            ?? throw new InvalidOperationException($"بند قرارداد با شناسه {dto.Id} یافت نشد.");

        clause.ClauseNumber = dto.ClauseNumber;
        clause.Title = dto.Title;
        clause.Category = dto.Category;
        clause.FullText = dto.FullText;
        clause.ObligationOwner = dto.ObligationOwner;
        clause.DueDate = dto.DueDate;
        clause.Status = dto.Status;
        clause.ComplianceNotes = dto.ComplianceNotes;
        clause.SortOrder = dto.SortOrder;

        await _context.SaveChangesAsync(cancellationToken);
        return clause;
    }

    public async Task<bool> DeleteClauseAsync(int clauseId, CancellationToken cancellationToken = default)
    {
        var clause = await _context.ConstructionContractClauses.FirstOrDefaultAsync(cl => cl.Id == clauseId, cancellationToken);
        if (clause == null) return false;

        _context.ConstructionContractClauses.Remove(clause);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<int> BulkImportStandardGeneralConditionsAsync(int contractId, CancellationToken cancellationToken = default)
    {
        var contractExists = await _context.ConstructionContracts.AnyAsync(c => c.Id == contractId, cancellationToken);
        if (!contractExists)
        {
            throw new InvalidOperationException($"قرارداد با شناسه {contractId} یافت نشد.");
        }

        var existingClauseNumbers = await _context.ConstructionContractClauses
            .Where(cl => cl.ConstructionContractId == contractId)
            .Select(cl => cl.ClauseNumber)
            .ToListAsync(cancellationToken);

        var templates = StandardContractClausesTemplate.GetStandard4311Clauses(contractId);
        var clausesToAdd = new List<ConstructionContractClause>();

        foreach (var t in templates)
        {
            // از درج بند تکراری با همان شماره ماده جلوگیری می‌گردد
            if (!existingClauseNumbers.Contains(t.ClauseNumber))
            {
                clausesToAdd.Add(new ConstructionContractClause
                {
                    ConstructionContractId = contractId,
                    ClauseNumber = t.ClauseNumber,
                    Title = t.Title,
                    Category = t.Category,
                    FullText = t.FullText,
                    ObligationOwner = t.ObligationOwner,
                    Status = ContractClauseStatus.Active,
                    SortOrder = t.SortOrder
                });
            }
        }

        if (clausesToAdd.Count > 0)
        {
            await _context.ConstructionContractClauses.AddRangeAsync(clausesToAdd, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);
        }

        return clausesToAdd.Count;
    }

    // ── ۳. الحاقیه‌ها و اصلاحیه‌های زمانی و مالی ────────────────────────────

    public async Task<List<ContractAmendmentDto>> GetAmendmentsAsync(int contractId, CancellationToken cancellationToken = default)
    {
        return await _context.ConstructionContractAmendments
            .AsNoTracking()
            .Where(a => a.ConstructionContractId == contractId)
            .OrderByDescending(a => a.SignDate)
            .Select(a => new ContractAmendmentDto
            {
                Id = a.Id,
                ConstructionContractId = a.ConstructionContractId,
                AmendmentNumber = a.AmendmentNumber,
                Title = a.Title,
                Type = a.Type,
                SignDate = a.SignDate,
                AmountDelta = a.AmountDelta,
                DurationDeltaDays = a.DurationDeltaDays,
                NewEffectiveEndDate = a.NewEffectiveEndDate,
                IsApproved = a.IsApproved,
                AttachmentPath = a.AttachmentPath,
                Description = a.Description
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<ConstructionContractAmendment> AddAmendmentAsync(CreateAmendmentDto dto, CancellationToken cancellationToken = default)
    {
        var amendment = new ConstructionContractAmendment
        {
            ConstructionContractId = dto.ConstructionContractId,
            AmendmentNumber = dto.AmendmentNumber,
            Title = dto.Title,
            Type = dto.Type,
            SignDate = dto.SignDate,
            AmountDelta = dto.AmountDelta,
            DurationDeltaDays = dto.DurationDeltaDays,
            NewEffectiveEndDate = dto.NewEffectiveEndDate,
            IsApproved = dto.IsApproved,
            AttachmentPath = dto.AttachmentPath,
            Description = dto.Description,
            CreatedAtUtc = DateTime.UtcNow
        };

        await _context.ConstructionContractAmendments.AddAsync(amendment, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        // به‌روزرسانی آنی و اتمیک محاسبات مالی و تاریخ پایان پیمان
        await _calculationService.RecalculateContractFinancialsAsync(dto.ConstructionContractId, cancellationToken);

        return amendment;
    }

    public async Task<ConstructionContractAmendment> UpdateAmendmentAsync(UpdateAmendmentDto dto, CancellationToken cancellationToken = default)
    {
        var amendment = await _context.ConstructionContractAmendments.FirstOrDefaultAsync(a => a.Id == dto.Id, cancellationToken)
            ?? throw new InvalidOperationException($"الحاقیه با شناسه {dto.Id} یافت نشد.");

        amendment.AmendmentNumber = dto.AmendmentNumber;
        amendment.Title = dto.Title;
        amendment.Type = dto.Type;
        amendment.SignDate = dto.SignDate;
        amendment.AmountDelta = dto.AmountDelta;
        amendment.DurationDeltaDays = dto.DurationDeltaDays;
        amendment.NewEffectiveEndDate = dto.NewEffectiveEndDate;
        amendment.IsApproved = dto.IsApproved;
        amendment.AttachmentPath = dto.AttachmentPath;
        amendment.Description = dto.Description;

        await _context.SaveChangesAsync(cancellationToken);

        // به‌روزرسانی آنی و اتمیک محاسبات مالی و تاریخ پایان پیمان
        await _calculationService.RecalculateContractFinancialsAsync(amendment.ConstructionContractId, cancellationToken);

        return amendment;
    }

    public async Task<bool> DeleteAmendmentAsync(int amendmentId, CancellationToken cancellationToken = default)
    {
        var amendment = await _context.ConstructionContractAmendments.FirstOrDefaultAsync(a => a.Id == amendmentId, cancellationToken);
        if (amendment == null) return false;

        var contractId = amendment.ConstructionContractId;
        _context.ConstructionContractAmendments.Remove(amendment);
        await _context.SaveChangesAsync(cancellationToken);

        // بازنگری مجدد محاسبات پس از حذف الحاقیه
        await _calculationService.RecalculateContractFinancialsAsync(contractId, cancellationToken);

        return true;
    }

    // ── ۴. ضمانت‌نامه‌ها و وثایق بانکی ──────────────────────────────────────

    public async Task<List<ContractGuaranteeDto>> GetGuaranteesAsync(int contractId, CancellationToken cancellationToken = default)
    {
        return await _context.ContractGuaranteeItems
            .AsNoTracking()
            .Where(g => g.ConstructionContractId == contractId)
            .OrderBy(g => g.ExpiryDate)
            .Select(g => new ContractGuaranteeDto
            {
                Id = g.Id,
                ConstructionContractId = g.ConstructionContractId,
                GuaranteeType = g.GuaranteeType,
                BankName = g.BankName,
                GuaranteeNumber = g.GuaranteeNumber,
                Amount = g.Amount,
                IssueDate = g.IssueDate,
                ExpiryDate = g.ExpiryDate,
                Status = g.Status,
                AttachmentPath = g.AttachmentPath,
                Notes = g.Notes
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<ContractGuaranteeItem> AddGuaranteeAsync(CreateGuaranteeDto dto, CancellationToken cancellationToken = default)
    {
        var item = new ContractGuaranteeItem
        {
            ConstructionContractId = dto.ConstructionContractId,
            GuaranteeType = dto.GuaranteeType,
            BankName = dto.BankName,
            GuaranteeNumber = dto.GuaranteeNumber,
            Amount = dto.Amount,
            IssueDate = dto.IssueDate,
            ExpiryDate = dto.ExpiryDate,
            Status = dto.Status,
            AttachmentPath = dto.AttachmentPath,
            Notes = dto.Notes,
            CreatedAtUtc = DateTime.UtcNow
        };

        await _context.ContractGuaranteeItems.AddAsync(item, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        return item;
    }

    public async Task<ContractGuaranteeItem> UpdateGuaranteeAsync(UpdateGuaranteeDto dto, CancellationToken cancellationToken = default)
    {
        var item = await _context.ContractGuaranteeItems.FirstOrDefaultAsync(g => g.Id == dto.Id, cancellationToken)
            ?? throw new InvalidOperationException($"ضمانت‌نامه با شناسه {dto.Id} یافت نشد.");

        item.GuaranteeType = dto.GuaranteeType;
        item.BankName = dto.BankName;
        item.GuaranteeNumber = dto.GuaranteeNumber;
        item.Amount = dto.Amount;
        item.IssueDate = dto.IssueDate;
        item.ExpiryDate = dto.ExpiryDate;
        item.Status = dto.Status;
        item.AttachmentPath = dto.AttachmentPath;
        item.Notes = dto.Notes;

        await _context.SaveChangesAsync(cancellationToken);
        return item;
    }

    public async Task<bool> DeleteGuaranteeAsync(int guaranteeId, CancellationToken cancellationToken = default)
    {
        var item = await _context.ContractGuaranteeItems.FirstOrDefaultAsync(g => g.Id == guaranteeId, cancellationToken);
        if (item == null) return false;

        _context.ContractGuaranteeItems.Remove(item);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    // ── ۵. صورت‌وضعیت‌های کارکرد و تعدیل (ثبت دستی و مرور) ───────────────────

    public async Task<List<ContractProgressStatementDto>> GetProgressStatementsAsync(int contractId, CancellationToken cancellationToken = default)
    {
        return await _context.ContractProgressStatements
            .AsNoTracking()
            .Where(p => p.ConstructionContractId == contractId)
            .OrderBy(p => p.StatementDate)
            .Select(p => new ContractProgressStatementDto
            {
                Id = p.Id,
                ConstructionContractId = p.ConstructionContractId,
                SourceSystem = p.SourceSystem,
                ExternalStatementId = p.ExternalStatementId,
                StatementNumber = p.StatementNumber,
                StatementType = p.StatementType,
                StatementDate = p.StatementDate,
                GrossCumulativeAmount = p.GrossCumulativeAmount,
                CurrentPeriodGrossAmount = p.CurrentPeriodGrossAmount,
                ApprovedAmount = p.ApprovedAmount,
                RetentionDeductionAmount = p.RetentionDeductionAmount,
                EmployerInsuranceWithheldAmount = p.EmployerInsuranceWithheldAmount,
                AdvanceAmortizationAmount = p.AdvanceAmortizationAmount,
                TaxOrOtherDeductions = p.TaxOrOtherDeductions,
                VatAmount = p.VatAmount,
                NetPayableAmount = p.NetPayableAmount,
                RahkaranVoucherNumber = p.RahkaranVoucherNumber,
                RahkaranVoucherDate = p.RahkaranVoucherDate,
                HasDiscrepancy = p.HasDiscrepancy,
                DiscrepancyNotes = p.DiscrepancyNotes,
                LastSyncedAtUtc = p.LastSyncedAtUtc,
                CreatedAtUtc = p.CreatedAtUtc
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<ContractProgressStatement> CreateManualProgressStatementAsync(CreateProgressStatementDto dto, CancellationToken cancellationToken = default)
    {
        var contract = await _context.ConstructionContracts
            .FirstOrDefaultAsync(c => c.Id == dto.ConstructionContractId && !c.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"قرارداد با شناسه {dto.ConstructionContractId} یافت نشد.");

        var statement = new ContractProgressStatement
        {
            ConstructionContractId = dto.ConstructionContractId,
            SourceSystem = "Manual",
            StatementNumber = dto.StatementNumber,
            StatementType = dto.StatementType,
            StatementDate = dto.StatementDate,
            GrossCumulativeAmount = dto.GrossCumulativeAmount,
            CurrentPeriodGrossAmount = dto.CurrentPeriodGrossAmount,
            ApprovedAmount = dto.ApprovedAmount,
            RetentionDeductionAmount = dto.RetentionDeductionAmount,
            EmployerInsuranceWithheldAmount = dto.EmployerInsuranceWithheldAmount,
            AdvanceAmortizationAmount = dto.AdvanceAmortizationAmount,
            TaxOrOtherDeductions = dto.TaxOrOtherDeductions,
            VatAmount = dto.VatAmount,
            NetPayableAmount = dto.NetPayableAmount,
            RahkaranVoucherNumber = dto.RahkaranVoucherNumber,
            RahkaranVoucherDate = dto.RahkaranVoucherDate,
            CreatedAtUtc = DateTime.UtcNow
        };

        // اعمال مغایرت‌یابی کسورات قانونی به صورت بلادرنگ
        _syncService?.ReconcileStatement(statement, contract);

        await _context.ContractProgressStatements.AddAsync(statement, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        return statement;
    }

    public async Task<ContractProgressStatement> UpdateProgressStatementAsync(UpdateProgressStatementDto dto, CancellationToken cancellationToken = default)
    {
        var statement = await _context.ContractProgressStatements
            .FirstOrDefaultAsync(p => p.Id == dto.Id, cancellationToken)
            ?? throw new InvalidOperationException($"صورت‌وضعیت با شناسه {dto.Id} یافت نشد.");

        var contract = await _context.ConstructionContracts
            .FirstOrDefaultAsync(c => c.Id == statement.ConstructionContractId && !c.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"قرارداد مرتبط با شناسه {statement.ConstructionContractId} یافت نشد.");

        statement.StatementNumber = dto.StatementNumber;
        statement.StatementType = dto.StatementType;
        statement.StatementDate = dto.StatementDate;
        statement.GrossCumulativeAmount = dto.GrossCumulativeAmount;
        statement.CurrentPeriodGrossAmount = dto.CurrentPeriodGrossAmount;
        statement.ApprovedAmount = dto.ApprovedAmount;
        statement.RetentionDeductionAmount = dto.RetentionDeductionAmount;
        statement.EmployerInsuranceWithheldAmount = dto.EmployerInsuranceWithheldAmount;
        statement.AdvanceAmortizationAmount = dto.AdvanceAmortizationAmount;
        statement.TaxOrOtherDeductions = dto.TaxOrOtherDeductions;
        statement.VatAmount = dto.VatAmount;
        statement.NetPayableAmount = dto.NetPayableAmount;
        statement.RahkaranVoucherNumber = dto.RahkaranVoucherNumber;
        statement.RahkaranVoucherDate = dto.RahkaranVoucherDate;

        _syncService?.ReconcileStatement(statement, contract);

        await _context.SaveChangesAsync(cancellationToken);
        return statement;
    }

    public async Task<bool> DeleteProgressStatementAsync(int statementId, CancellationToken cancellationToken = default)
    {
        var statement = await _context.ContractProgressStatements
            .FirstOrDefaultAsync(p => p.Id == statementId, cancellationToken);

        if (statement == null) return false;

        _context.ContractProgressStatements.Remove(statement);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    // ── ۶. اشتراک‌های هشدار هوشمند و تاریخچه لاگ‌ها ───────────────────────────

    public async Task<List<ContractAlertSubscriptionDto>> GetAlertSubscriptionsAsync(int contractId, CancellationToken cancellationToken = default)
    {
        return await _context.ContractAlertSubscriptions
            .AsNoTracking()
            .Where(s => s.ConstructionContractId == contractId)
            .OrderByDescending(s => s.Id)
            .Select(s => new ContractAlertSubscriptionDto
            {
                Id = s.Id,
                ConstructionContractId = s.ConstructionContractId,
                UserId = s.UserId,
                RecipientFullName = s.RecipientFullName,
                MobileNumber = s.MobileNumber,
                Channel = s.Channel,
                RialWarningThresholdsCsv = s.RialWarningThresholdsCsv,
                DaysWarningThresholdsCsv = s.DaysWarningThresholdsCsv,
                NotifyOnOverrun = s.NotifyOnOverrun,
                IsActive = s.IsActive,
                CreatedAtUtc = s.CreatedAtUtc
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<ContractAlertSubscription> AddAlertSubscriptionAsync(CreateAlertSubscriptionDto dto, CancellationToken cancellationToken = default)
    {
        var subscription = new ContractAlertSubscription
        {
            ConstructionContractId = dto.ConstructionContractId,
            UserId = dto.UserId,
            RecipientFullName = dto.RecipientFullName,
            MobileNumber = dto.MobileNumber,
            Channel = dto.Channel,
            RialWarningThresholdsCsv = string.IsNullOrWhiteSpace(dto.RialWarningThresholdsCsv) ? "75,85,90,95,100" : dto.RialWarningThresholdsCsv.Trim(),
            DaysWarningThresholdsCsv = string.IsNullOrWhiteSpace(dto.DaysWarningThresholdsCsv) ? "30,15,10,5,1,0" : dto.DaysWarningThresholdsCsv.Trim(),
            NotifyOnOverrun = dto.NotifyOnOverrun,
            IsActive = dto.IsActive,
            CreatedAtUtc = DateTime.UtcNow
        };

        await _context.ContractAlertSubscriptions.AddAsync(subscription, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        return subscription;
    }

    public async Task<ContractAlertSubscription> UpdateAlertSubscriptionAsync(UpdateAlertSubscriptionDto dto, CancellationToken cancellationToken = default)
    {
        var subscription = await _context.ContractAlertSubscriptions
            .FirstOrDefaultAsync(s => s.Id == dto.Id, cancellationToken)
            ?? throw new InvalidOperationException($"اشتراک هشدار با شناسه {dto.Id} یافت نشد.");

        subscription.UserId = dto.UserId;
        subscription.RecipientFullName = dto.RecipientFullName;
        subscription.MobileNumber = dto.MobileNumber;
        subscription.Channel = dto.Channel;
        subscription.RialWarningThresholdsCsv = dto.RialWarningThresholdsCsv;
        subscription.DaysWarningThresholdsCsv = dto.DaysWarningThresholdsCsv;
        subscription.NotifyOnOverrun = dto.NotifyOnOverrun;
        subscription.IsActive = dto.IsActive;

        await _context.SaveChangesAsync(cancellationToken);
        return subscription;
    }

    public async Task<bool> DeleteAlertSubscriptionAsync(int subscriptionId, CancellationToken cancellationToken = default)
    {
        var subscription = await _context.ContractAlertSubscriptions
            .FirstOrDefaultAsync(s => s.Id == subscriptionId, cancellationToken);

        if (subscription == null) return false;

        _context.ContractAlertSubscriptions.Remove(subscription);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<List<ContractAlertLogDto>> GetAlertLogsAsync(int contractId, CancellationToken cancellationToken = default)
    {
        return await _context.ContractAlertLogs
            .AsNoTracking()
            .Where(l => l.ConstructionContractId == contractId)
            .OrderByDescending(l => l.SentAtUtc)
            .Select(l => new ContractAlertLogDto
            {
                Id = l.Id,
                ConstructionContractId = l.ConstructionContractId,
                SubscriptionId = l.SubscriptionId,
                RecipientFullName = l.Subscription != null ? l.Subscription.RecipientFullName : null,
                MobileNumber = l.MobileNumber,
                MetricType = l.MetricType,
                ThresholdKey = l.ThresholdKey,
                Channel = l.Channel,
                MessageBody = l.MessageBody,
                IsSuccess = l.IsSuccess,
                ProviderResponse = l.ProviderResponse,
                SentAtUtc = l.SentAtUtc
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<ContractAlertEvaluationResultDto> TriggerContractAlertEvaluationAsync(int contractId, bool forceResend = false, CancellationToken cancellationToken = default)
    {
        if (_alertEvaluatorService == null)
        {
            throw new InvalidOperationException("سرویس ارزیابی هشدارها در سیستم مقداردهی نشده است.");
        }

        return await _alertEvaluatorService.EvaluateContractAlertsAsync(contractId, forceResend, cancellationToken);
    }

    // ── ۷. آمار داشبورد و دیده‌بان پروژه‌های در معرض ریسک ────────────────────

    public async Task<ContractingDashboardSummaryDto> GetDashboardSummaryAsync(CancellationToken cancellationToken = default)
    {
        var activeContracts = await _context.ConstructionContracts
            .AsNoTracking()
            .Where(c => !c.IsDeleted && c.Status != ContractingProjectStatus.Closed && c.Status != ContractingProjectStatus.Terminated)
            .Include(c => c.InsuranceEntries)
            .Include(c => c.ProgressStatements)
            .ToListAsync(cancellationToken);

        var now = DateTime.UtcNow.Date;
        int criticalRialCreditCount = 0;
        int expiringSoonCount = 0;
        decimal totalRemainingCredit = 0m;
        var watchlist = new List<ContractWatchlistItemDto>();

        foreach (var c in activeContracts)
        {
            var totalUsed = c.InsuranceEntries.Sum(e => e.DeclaredInsuranceAmount);
            var remaining = c.TotalInsuranceCeilingAmount - totalUsed;
            totalRemainingCredit += remaining;

            var rialUsagePercent = c.TotalInsuranceCeilingAmount > 0
                ? Math.Round((totalUsed / c.TotalInsuranceCeilingAmount) * 100m, 2, MidpointRounding.AwayFromZero)
                : 0m;
            var isOverrun = c.TotalInsuranceCeilingAmount > 0 && totalUsed > c.TotalInsuranceCeilingAmount;

            if (isOverrun || rialUsagePercent >= 90.0m)
            {
                criticalRialCreditCount++;
            }

            var effectiveEnd = c.EffectiveEndDate ?? c.InitialEndDate;
            int remainingDays = effectiveEnd.HasValue ? (int)(effectiveEnd.Value.Date - now).TotalDays : 999;
            if (remainingDays <= 30 && remainingDays > 0)
            {
                expiringSoonCount++;
            }

            // Health Statuses
            ContractCreditHealthStatus rialHealth;
            string rialHealthTitle;
            if (isOverrun)
            {
                rialHealth = ContractCreditHealthStatus.Overrun;
                rialHealthTitle = "اضافه مصرف مازاد بر سقف";
            }
            else if (rialUsagePercent >= 90m)
            {
                rialHealth = ContractCreditHealthStatus.Critical;
                rialHealthTitle = "بحرانی (بیش از ۹۰٪)";
            }
            else if (rialUsagePercent >= 75m)
            {
                rialHealth = ContractCreditHealthStatus.Warning;
                rialHealthTitle = "آستانه هشدار (۷۵ الی ۸۹.۹٪)";
            }
            else
            {
                rialHealth = ContractCreditHealthStatus.Healthy;
                rialHealthTitle = "عادی و مطلوب";
            }

            ContractTimeHealthStatus timeHealth;
            string timeHealthTitle;
            if (remainingDays <= 0)
            {
                timeHealth = ContractTimeHealthStatus.Expired;
                timeHealthTitle = "منقضی‌شده";
            }
            else if (remainingDays <= 10)
            {
                timeHealth = ContractTimeHealthStatus.Critical;
                timeHealthTitle = "بحرانی (۱ الی ۱۰ روز)";
            }
            else if (remainingDays <= 30)
            {
                timeHealth = ContractTimeHealthStatus.Warning;
                timeHealthTitle = "هشدار (۱۱ الی ۳۰ روز)";
            }
            else
            {
                timeHealth = ContractTimeHealthStatus.Healthy;
                timeHealthTitle = "مطلوب (بیش از ۳۰ روز)";
            }

            var approvedProgress = c.ProgressStatements.Any()
                ? Math.Max(c.ProgressStatements.Sum(s => s.ApprovedAmount), c.ProgressStatements.Max(s => s.GrossCumulativeAmount))
                : 0m;
            var finProgressPercent = c.EffectiveContractAmount > 0
                ? Math.Round((approvedProgress / c.EffectiveContractAmount) * 100m, 2, MidpointRounding.AwayFromZero)
                : 0m;
            var outpaceDelta = rialUsagePercent - finProgressPercent;
            var isOutpacing = outpaceDelta > 15m;

            // محاسبه امتیاز شدت ریسک جهت دیده‌بان
            int riskScore = 0;
            if (isOverrun)
            {
                riskScore = 1000 + (int)Math.Min(rialUsagePercent, 500m);
            }
            else if (rialUsagePercent >= 90m)
            {
                riskScore = 700 + (int)rialUsagePercent;
            }
            else if (remainingDays <= 0)
            {
                riskScore = 600;
            }
            else if (remainingDays <= 30)
            {
                riskScore = 400 + Math.Max(0, (30 - remainingDays) * 5);
            }
            else if (isOutpacing)
            {
                riskScore = 300 + (int)Math.Min(outpaceDelta, 100m);
            }
            else if (rialUsagePercent >= 75m)
            {
                riskScore = 200 + (int)rialUsagePercent;
            }

            if (riskScore > 0)
            {
                watchlist.Add(new ContractWatchlistItemDto
                {
                    ContractId = c.Id,
                    ContractNumber = c.ContractNumber,
                    Title = c.Title,
                    ProjectName = c.ProjectName,
                    EmployerName = c.EmployerName,
                    EffectiveContractAmount = c.EffectiveContractAmount,
                    TotalInsuranceCeiling = c.TotalInsuranceCeilingAmount,
                    TotalUsedInsurance = totalUsed,
                    RemainingRialCredit = remaining,
                    RialUsagePercent = rialUsagePercent,
                    RialHealthStatus = rialHealth,
                    RialHealthStatusTitle = rialHealthTitle,
                    RemainingDays = remainingDays,
                    TimeHealthStatus = timeHealth,
                    TimeHealthStatusTitle = timeHealthTitle,
                    IsInsuranceOutpacing = isOutpacing,
                    OutpacingDeltaPercent = outpaceDelta,
                    RiskSeverityScore = riskScore
                });
            }
        }

        return new ContractingDashboardSummaryDto
        {
            TotalActiveContracts = activeContracts.Count,
            TotalEffectiveContractValue = activeContracts.Sum(c => c.EffectiveContractAmount),
            CriticalRialCreditContractsCount = criticalRialCreditCount,
            ExpiringSoonContractsCount = expiringSoonCount,
            TotalRemainingInsuranceCredit = totalRemainingCredit,
            Watchlist = watchlist.OrderByDescending(w => w.RiskSeverityScore).ToList()
        };
    }
}
