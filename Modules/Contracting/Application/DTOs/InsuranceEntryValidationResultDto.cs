namespace OfficeAutomation.Modules.Contracting.Application.DTOs;

/// <summary>
/// نتیجه پیش‌نمایش و ارزیابی اعتبار ریالی قبل یا حین ثبت لیست ماهانه بیمه
/// </summary>
public class InsuranceEntryValidationResultDto
{
    /// <summary>مجموع کل سقف اعتبار ریالی بیمه ماده ۳۸ پیمان</summary>
    public decimal TotalInsuranceCeiling { get; set; }

    /// <summary>مجموع مصرف فعلی ثبت‌شده در پیمان (بدون احتساب ردیف در حال ویرایش)</summary>
    public decimal CurrentTotalUsed { get; set; }

    /// <summary>مبلغ پیشنهادی جهت ثبت یا ویرایش (ریال)</summary>
    public decimal ProposedAmount { get; set; }

    /// <summary>مجموع کل مصرف پیش‌بینی‌شده با احتساب این ردیف</summary>
    public decimal NewTotalUsed { get; set; }

    /// <summary>مانده اعتبار ریالی جدید پس از احتساب این ردیف</summary>
    public decimal NewRemainingRialCredit { get; set; }

    /// <summary>درصد مصرف جدید نسبت به سقف پیمان</summary>
    public decimal NewUsagePercent { get; set; }

    /// <summary>آیا ثبت این مبلغ باعث عبور از سقف مجاز بیمه می‌شود؟</summary>
    public bool WillExceedCeiling { get; set; }

    /// <summary>مبلغ مازاد بر سقف در صورت عبور (ریال)</summary>
    public decimal ExceedAmount { get; set; }

    /// <summary>آیا نیاز به تایید صریح کاربر یا مجوز اضافه مصرف دارد؟</summary>
    public bool RequiresAcknowledgment { get; set; }

    /// <summary>پیام هشدار فارسی گویا و شفاف</summary>
    public string? WarningMessage { get; set; }

    /// <summary>نام مستعار پیام هشدار فارسی</summary>
    public string? PersianWarningMessage => WarningMessage;
}
