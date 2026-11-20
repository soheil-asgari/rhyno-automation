namespace OfficeAutomation.Modules.Contracting.Application.DTOs;

public class CreateGuaranteeDto
{
    public int ConstructionContractId { get; set; }
    public string GuaranteeType { get; set; } = string.Empty;
    public string BankName { get; set; } = string.Empty;
    public string GuaranteeNumber { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime IssueDate { get; set; }
    public string? IssueDateShamsi { get; set; }
    public DateTime ExpiryDate { get; set; }
    public string? ExpiryDateShamsi { get; set; }
    public string Status { get; set; } = "Active";
    public string? AttachmentPath { get; set; }
    public string? Notes { get; set; }
}

public class UpdateGuaranteeDto
{
    public int Id { get; set; }
    public string GuaranteeType { get; set; } = string.Empty;
    public string BankName { get; set; } = string.Empty;
    public string GuaranteeNumber { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime IssueDate { get; set; }
    public string? IssueDateShamsi { get; set; }
    public DateTime ExpiryDate { get; set; }
    public string? ExpiryDateShamsi { get; set; }
    public string Status { get; set; } = "Active";
    public string? AttachmentPath { get; set; }
    public string? Notes { get; set; }
}

public class ContractGuaranteeDto
{
    public int Id { get; set; }
    public int ConstructionContractId { get; set; }
    public string GuaranteeType { get; set; } = string.Empty;
    public string BankName { get; set; } = string.Empty;
    public string GuaranteeNumber { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime IssueDate { get; set; }
    public string? IssueDateShamsi { get; set; }
    public DateTime ExpiryDate { get; set; }
    public string? ExpiryDateShamsi { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? AttachmentPath { get; set; }
    public string? Notes { get; set; }
}
