namespace OfficeAutomation.Modules.Contracting.Infrastructure.Rahkaran;

/// <summary>
/// تنظیمات اتصال و قالب‌های پرس‌وجوی SQL راهکاران جهت همگام‌سازی صورت‌وضعیت‌ها
/// </summary>
public class RahkaranOptions
{
    public const string SectionName = "Contracting:Rahkaran";

    /// <summary>رشته اتصال مستقیم به پایگاه داده راهکاران (در صورت عدم استفاده از اتصالات ذخیره‌شده)</summary>
    public string? ConnectionString { get; set; }

    /// <summary>شناسه اتصال دیتابیس در جدول ManagementDatabaseConnections</summary>
    public int? ConnectionId { get; set; }

    /// <summary>آستانه تلرانس گردکرد ریالی جهت اعلام مغایرت (پیش‌فرض: ۱,۰۰۰ ریال)</summary>
    public decimal RoundingTolerance { get; set; } = 1000.0m;

    /// <summary>
    /// قالب دستور پرس‌وجوی SQL برای خواندن صورت‌وضعیت‌ها از جداول/ویوهای راهکاران.
    /// پارامترهای مجاز: @DLCode (کد تفصیلی پیمان) و @ContractCode (کد قرارداد در راهکاران)
    /// </summary>
    public string QueryTemplate { get; set; } = """
        SELECT 
            CAST(ps.StatementId AS NVARCHAR(100)) AS ExternalStatementId,
            CAST(ps.StatementNumber AS NVARCHAR(50)) AS StatementNumber,
            ISNULL(ps.StatementType, N'موقت') AS StatementType,
            ps.StatementDate,
            ISNULL(ps.GrossCumulativeAmount, 0) AS GrossCumulativeAmount,
            ISNULL(ps.CurrentPeriodGrossAmount, 0) AS CurrentPeriodGrossAmount,
            ISNULL(ps.ApprovedAmount, 0) AS ApprovedAmount,
            ISNULL(ps.RetentionDeductionAmount, 0) AS RetentionDeductionAmount,
            ISNULL(ps.EmployerInsuranceWithheldAmount, 0) AS EmployerInsuranceWithheldAmount,
            ISNULL(ps.AdvanceAmortizationAmount, 0) AS AdvanceAmortizationAmount,
            ISNULL(ps.TaxOrOtherDeductions, 0) AS TaxOrOtherDeductions,
            ISNULL(ps.VatAmount, 0) AS VatAmount,
            ISNULL(ps.NetPayableAmount, 0) AS NetPayableAmount,
            CAST(ps.VoucherNumber AS NVARCHAR(50)) AS RahkaranVoucherNumber,
            ps.VoucherDate AS RahkaranVoucherDate
        FROM vw_Rahkaran_ContractProgressStatements ps
        WHERE (@DLCode IS NOT NULL AND ps.DLCode = @DLCode)
           OR (@ContractCode IS NOT NULL AND ps.ContractCode = @ContractCode)
        ORDER BY ps.StatementDate ASC
        """;
}
