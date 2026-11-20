namespace OfficeAutomation.Modules.Contracting.Application.DTOs;

/// <summary>
/// نتایج محاسبات مالی، سقف بیمه ماده ۳۸ و کسورات قانونی قرارداد پیمانکاری
/// </summary>
public class ContractCalculationResultDto
{
    /// <summary>مبلغ موثر پیمان (مبلغ اولیه + مجموع تغییرات الحاقیه‌ها)</summary>
    public decimal EffectiveContractAmount { get; set; }

    /// <summary>سهم بیمه پیمانکار (۱.۶٪ پیمان‌های عمرانی)</summary>
    public decimal ContractorInsuranceAmount { get; set; }

    /// <summary>سهم سپرده بیمه کارفرما (۵.۰٪ پیمان‌های عمرانی)</summary>
    public decimal EmployerInsuranceAmount { get; set; }

    /// <summary>سقف ریالی مجاز ارسال لیست حق بیمه (۶.۶٪)</summary>
    public decimal TotalInsuranceCeilingAmount { get; set; }

    /// <summary>مبلغ کل سپرده حسن انجام کار مکسوره (۱۰٪)</summary>
    public decimal GoodPerformanceRetentionAmount { get; set; }

    /// <summary>مبلغ کل مالیات بر ارزش افزوده (۱۰٪)</summary>
    public decimal VatAmount { get; set; }

    /// <summary>مبلغ نهایی پیمان با احتساب مالیات بر ارزش افزوده</summary>
    public decimal TotalAmountWithVat { get; set; }

    /// <summary>برآورد خالص دریافتی پیمانکار پس از کسر کسورات قانونی</summary>
    public decimal EstimatedNetReceivable { get; set; }

    /// <summary>نرخ سهم بیمه پیمانکار (درصد)</summary>
    public decimal ContractorInsuranceRate { get; set; }

    /// <summary>نرخ سهم بیمه کارفرما (درصد)</summary>
    public decimal EmployerInsuranceRate { get; set; }

    /// <summary>نرخ کل حق بیمه ماده ۳۸ (درصد)</summary>
    public decimal TotalInsuranceRate { get; set; }

    /// <summary>نرخ سپرده حسن انجام کار (درصد)</summary>
    public decimal GoodPerformanceRetentionRate { get; set; }

    /// <summary>نرخ مالیات بر ارزش افزوده (درصد)</summary>
    public decimal VatRate { get; set; }
}
