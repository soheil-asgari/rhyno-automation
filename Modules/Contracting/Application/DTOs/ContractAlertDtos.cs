using OfficeAutomation.Modules.Contracting.Domain.Enums;

namespace OfficeAutomation.Modules.Contracting.Application.DTOs;

public class ContractAlertEvaluationResultDto
{
    public int ContractId { get; set; }
    public string ContractTitle { get; set; } = string.Empty;
    public int TriggeredAlertsCount { get; set; }
    public int SmsSentCount { get; set; }
    public int InAppSentCount { get; set; }
    public List<string> DispatchedMessages { get; set; } = [];
}

public class CreateAlertSubscriptionDto
{
    public int ConstructionContractId { get; set; }
    public string? UserId { get; set; }
    public string RecipientFullName { get; set; } = string.Empty;
    public string MobileNumber { get; set; } = string.Empty;
    public AlertChannel Channel { get; set; } = AlertChannel.Both;
    public string RialWarningThresholdsCsv { get; set; } = "75,85,90,95,100";
    public string DaysWarningThresholdsCsv { get; set; } = "30,15,10,5,1,0";
    public bool NotifyOnOverrun { get; set; } = true;
    public bool IsActive { get; set; } = true;
}

public class UpdateAlertSubscriptionDto
{
    public int Id { get; set; }
    public string? UserId { get; set; }
    public string RecipientFullName { get; set; } = string.Empty;
    public string MobileNumber { get; set; } = string.Empty;
    public AlertChannel Channel { get; set; }
    public string RialWarningThresholdsCsv { get; set; } = string.Empty;
    public string DaysWarningThresholdsCsv { get; set; } = string.Empty;
    public bool NotifyOnOverrun { get; set; }
    public bool IsActive { get; set; }
}

public class ContractAlertSubscriptionDto
{
    public int Id { get; set; }
    public int ConstructionContractId { get; set; }
    public string? UserId { get; set; }
    public string RecipientFullName { get; set; } = string.Empty;
    public string MobileNumber { get; set; } = string.Empty;
    public AlertChannel Channel { get; set; }
    public string RialWarningThresholdsCsv { get; set; } = string.Empty;
    public string DaysWarningThresholdsCsv { get; set; } = string.Empty;
    public bool NotifyOnOverrun { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public class ContractAlertLogDto
{
    public int Id { get; set; }
    public int ConstructionContractId { get; set; }
    public int? SubscriptionId { get; set; }
    public string? RecipientFullName { get; set; }
    public string? MobileNumber { get; set; }
    public AlertMetricType MetricType { get; set; }
    public string ThresholdKey { get; set; } = string.Empty;
    public AlertChannel Channel { get; set; }
    public string MessageBody { get; set; } = string.Empty;
    public bool IsSuccess { get; set; }
    public string? ProviderResponse { get; set; }
    public DateTime SentAtUtc { get; set; }
}
