namespace OfficeAutomation.Modules.Contracting.Domain.Enums;

/// <summary>
/// نوع پیمان و نرخ‌های استاندارد حق بیمه تامین اجتماعی (ماده ۳۸ قانون تامین اجتماعی)
/// </summary>
public enum ContractingInsuranceType
{
    /// <summary>پیمان طرح‌های عمرانی (۶.۶٪ - ۱.۶٪ پیمانکار + ۵٪ کارفرما)</summary>
    CivilConstruction_6_6 = 1,

    /// <summary>پیمان غیرعمرانی با مصالح (۷.۸٪ - شامل حق بیمه و بیکاری)</summary>
    NonCivil_7_8 = 2,

    /// <summary>پیمان غیرعمرانی دستمزدی / بدون مصالح (۱۶.۶۷٪)</summary>
    NonCivil_16_67 = 3,

    /// <summary>سفارشی / نرخ توافقی خاص</summary>
    Custom = 99
}
