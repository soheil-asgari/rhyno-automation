using OfficeAutomation.Modules.Contracting.Domain.Enums;

namespace OfficeAutomation.Modules.Contracting.Application.DTOs;

public class CreateClauseDto
{
    public int ConstructionContractId { get; set; }
    public string ClauseNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public ContractClauseCategory Category { get; set; } = ContractClauseCategory.General;
    public string FullText { get; set; } = string.Empty;
    public string ObligationOwner { get; set; } = "پیمانکار";
    public DateTime? DueDate { get; set; }
    public string? DueDateShamsi { get; set; }
    public ContractClauseStatus Status { get; set; } = ContractClauseStatus.Active;
    public string? ComplianceNotes { get; set; }
    public int SortOrder { get; set; }
}

public class UpdateClauseDto
{
    public int Id { get; set; }
    public string ClauseNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public ContractClauseCategory Category { get; set; }
    public string FullText { get; set; } = string.Empty;
    public string ObligationOwner { get; set; } = "پیمانکار";
    public DateTime? DueDate { get; set; }
    public string? DueDateShamsi { get; set; }
    public ContractClauseStatus Status { get; set; }
    public string? ComplianceNotes { get; set; }
    public int SortOrder { get; set; }
}

public class ContractClauseDto
{
    public int Id { get; set; }
    public int ConstructionContractId { get; set; }
    public string ClauseNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public ContractClauseCategory Category { get; set; }
    public string FullText { get; set; } = string.Empty;
    public string ObligationOwner { get; set; } = string.Empty;
    public DateTime? DueDate { get; set; }
    public string? DueDateShamsi { get; set; }
    public ContractClauseStatus Status { get; set; }
    public string? ComplianceNotes { get; set; }
    public int SortOrder { get; set; }
}
