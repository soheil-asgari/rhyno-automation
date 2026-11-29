using OfficeAutomation.Modules.Contracting.Domain.Enums;

namespace OfficeAutomation.Modules.Contracting.Application.DTOs;

public class CreateContractDto
{
    public string ContractNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string ProjectName { get; set; } = string.Empty;
    public string? ProjectLocation { get; set; }
    public int? EmployerId { get; set; }
    public string EmployerName { get; set; } = string.Empty;
    public string? EmployerNationalId { get; set; }
    public string WorkshopCode { get; set; } = string.Empty;
    public string ContractRowCode { get; set; } = string.Empty;
    public string? RahkaranDetailCode { get; set; }
    public string? RahkaranContractCode { get; set; }
    public ContractingProjectStatus Status { get; set; } = ContractingProjectStatus.Active;

    public DateTime? SignDate { get; set; }
    public string? SignDateShamsi { get; set; }
    public DateTime? LandHandoverDate { get; set; }
    public string? LandHandoverDateShamsi { get; set; }
    public DateTime? InitialEndDate { get; set; }
    public string? InitialEndDateShamsi { get; set; }
    public int? InitialDurationDays { get; set; }

    public decimal InitialContractAmount { get; set; }
    public ContractingInsuranceType InsuranceType { get; set; } = ContractingInsuranceType.CivilConstruction_6_6;
    public decimal? ContractorInsuranceRate { get; set; }
    public decimal? EmployerInsuranceRate { get; set; }
    public decimal? GoodPerformanceRetentionRate { get; set; }
    public decimal? VatRate { get; set; }
    public decimal? AdvancePaymentRate { get; set; }
    public decimal AdvancePaymentAmount { get; set; }

    public string? Notes { get; set; }
    public string? CreatedByUserId { get; set; }
}

public class UpdateContractDto
{
    public int Id { get; set; }
    public string ContractNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string ProjectName { get; set; } = string.Empty;
    public string? ProjectLocation { get; set; }
    public int? EmployerId { get; set; }
    public string EmployerName { get; set; } = string.Empty;
    public string? EmployerNationalId { get; set; }
    public string WorkshopCode { get; set; } = string.Empty;
    public string ContractRowCode { get; set; } = string.Empty;
    public string? RahkaranDetailCode { get; set; }
    public string? RahkaranContractCode { get; set; }
    public ContractingProjectStatus Status { get; set; }

    public DateTime? SignDate { get; set; }
    public string? SignDateShamsi { get; set; }
    public DateTime? LandHandoverDate { get; set; }
    public string? LandHandoverDateShamsi { get; set; }
    public DateTime? InitialEndDate { get; set; }
    public string? InitialEndDateShamsi { get; set; }
    public int? InitialDurationDays { get; set; }

    public decimal InitialContractAmount { get; set; }
    public ContractingInsuranceType InsuranceType { get; set; }
    public decimal? ContractorInsuranceRate { get; set; }
    public decimal? EmployerInsuranceRate { get; set; }
    public decimal? GoodPerformanceRetentionRate { get; set; }
    public decimal? VatRate { get; set; }
    public decimal? AdvancePaymentRate { get; set; }
    public decimal AdvancePaymentAmount { get; set; }

    public bool HasArticle38Clearance { get; set; }
    public string? ClearanceNumber { get; set; }
    public DateTime? ClearanceDate { get; set; }
    public string? ClearanceDateShamsi { get; set; }
    public string? Notes { get; set; }
}

public class ContractListItemDto
{
    public int Id { get; set; }
    public string ContractNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string ProjectName { get; set; } = string.Empty;
    public string EmployerName { get; set; } = string.Empty;
    public string WorkshopCode { get; set; } = string.Empty;
    public string ContractRowCode { get; set; } = string.Empty;
    public ContractingProjectStatus Status { get; set; }
    public decimal InitialContractAmount { get; set; }
    public decimal ApprovedAmendmentsDelta { get; set; }
    public decimal EffectiveContractAmount { get; set; }
    public decimal TotalInsuranceCeilingAmount { get; set; }
    public decimal TotalUsedInsurance { get; set; }
    public decimal RemainingInsuranceCredit { get; set; }
    public decimal InsuranceUsagePercent { get; set; }
    public ContractCreditHealthStatus HealthStatus { get; set; }
    public ContractTimeHealthStatus TimeHealthStatus { get; set; }
    public bool IsOverrun { get; set; }
    public DateTime? EffectiveEndDate { get; set; }
    public int RemainingDays { get; set; }
    public bool HasArticle38Clearance { get; set; }
}

public class ContractDetailDto
{
    public int Id { get; set; }
    public string ContractNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string ProjectName { get; set; } = string.Empty;
    public string? ProjectLocation { get; set; }
    public int? EmployerId { get; set; }
    public string EmployerName { get; set; } = string.Empty;
    public string? EmployerNationalId { get; set; }
    public string WorkshopCode { get; set; } = string.Empty;
    public string ContractRowCode { get; set; } = string.Empty;
    public string? RahkaranDetailCode { get; set; }
    public string? RahkaranContractCode { get; set; }
    public ContractingProjectStatus Status { get; set; }

    public DateTime? SignDate { get; set; }
    public DateTime? LandHandoverDate { get; set; }
    public DateTime? InitialEndDate { get; set; }
    public DateTime? EffectiveEndDate { get; set; }
    public int? InitialDurationDays { get; set; }

    public decimal InitialContractAmount { get; set; }
    public decimal ApprovedAmendmentsDelta { get; set; }
    public decimal EffectiveContractAmount { get; set; }
    public ContractingInsuranceType InsuranceType { get; set; }
    public decimal ContractorInsuranceRate { get; set; }
    public decimal EmployerInsuranceRate { get; set; }
    public decimal TotalInsuranceRate { get; set; }
    public decimal GoodPerformanceRetentionRate { get; set; }
    public decimal VatRate { get; set; }
    public decimal AdvancePaymentRate { get; set; }
    public decimal AdvancePaymentAmount { get; set; }

    public decimal ContractorInsuranceAmount { get; set; }
    public decimal EmployerInsuranceAmount { get; set; }
    public decimal TotalInsuranceCeilingAmount { get; set; }
    public decimal GoodPerformanceRetentionAmount { get; set; }
    public decimal VatAmount { get; set; }
    public decimal TotalAmountWithVat { get; set; }

    public bool HasArticle38Clearance { get; set; }
    public string? ClearanceNumber { get; set; }
    public DateTime? ClearanceDate { get; set; }
    public string? ClearanceDateShamsi { get; set; }
    public string? Notes { get; set; }

    public List<ContractClauseDto> Clauses { get; set; } = [];
    public List<ContractAmendmentDto> Amendments { get; set; } = [];
    public List<ContractGuaranteeDto> Guarantees { get; set; } = [];
    public List<ContractProgressStatementDto> ProgressStatements { get; set; } = [];
    public ContractInsuranceCreditSummaryDto? InsuranceCreditSummary { get; set; }
}

public class ContractFilterDto
{
    public string? SearchTerm { get; set; }
    public ContractingProjectStatus? Status { get; set; }
    public string? WorkshopCode { get; set; }
    public string? ContractRowCode { get; set; }
    public int? EmployerId { get; set; }
    public string? EmployerName { get; set; }
    public ContractCreditHealthStatus? InsuranceHealth { get; set; }
}
