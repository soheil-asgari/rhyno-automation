using OfficeAutomation.Modules.Contracting.Domain.Enums;

namespace OfficeAutomation.Modules.Contracting.Application.DTOs;

public class CreateAmendmentDto
{
    public int ConstructionContractId { get; set; }
    public string AmendmentNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public AmendmentType Type { get; set; } = AmendmentType.ScopeChange;
    public DateTime SignDate { get; set; } = DateTime.UtcNow;
    public string? SignDateShamsi { get; set; }
    public decimal AmountDelta { get; set; }
    public int DurationDeltaDays { get; set; }
    public DateTime? NewEffectiveEndDate { get; set; }
    public string? NewEffectiveEndDateShamsi { get; set; }
    public bool IsApproved { get; set; } = true;
    public string? AttachmentPath { get; set; }
    public string? Description { get; set; }
}

public class UpdateAmendmentDto
{
    public int Id { get; set; }
    public string AmendmentNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public AmendmentType Type { get; set; }
    public DateTime SignDate { get; set; }
    public string? SignDateShamsi { get; set; }
    public decimal AmountDelta { get; set; }
    public int DurationDeltaDays { get; set; }
    public DateTime? NewEffectiveEndDate { get; set; }
    public string? NewEffectiveEndDateShamsi { get; set; }
    public bool IsApproved { get; set; }
    public string? AttachmentPath { get; set; }
    public string? Description { get; set; }
}

public class ContractAmendmentDto
{
    public int Id { get; set; }
    public int ConstructionContractId { get; set; }
    public string AmendmentNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public AmendmentType Type { get; set; }
    public DateTime SignDate { get; set; }
    public string? SignDateShamsi { get; set; }
    public decimal AmountDelta { get; set; }
    public int DurationDeltaDays { get; set; }
    public DateTime? NewEffectiveEndDate { get; set; }
    public string? NewEffectiveEndDateShamsi { get; set; }
    public bool IsApproved { get; set; }
    public string? AttachmentPath { get; set; }
    public string? Description { get; set; }
}
