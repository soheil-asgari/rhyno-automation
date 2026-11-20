using System.Globalization;
using OfficeAutomation.Utilities;

namespace OfficeAutomation.Modules.Contracting.Application.Services;

/// <summary>
/// ابزار استاندارد تبدیل، اعتبارسنجی و فرمت‌بندی تاریخ‌های شمسی و ارقام فارسی در ماژول پیمانکاری ساختمانی
/// </summary>
public static class ContractingDateHelper
{
    private static readonly PersianCalendar Persian = new();

    /// <summary>
    /// تبدیل رشته تاریخ شمسی (مانند "1405/08/25" یا "۱۴۰۵/۰۸/۲۵" یا با خط تیره) به تاریخ میلادی UTC
    /// </summary>
    public static DateTime? ParseJalaliDate(string? input, bool toUtc = true)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return null;
        }

        // ۱. نرمال‌سازی حروف و ارقام فارسی/عربی به ارقام انگلیسی
        var normalized = PersianTextNormalizer.NormalizeText(input.Trim());

        // ۲. جداسازی اجزا با جداکننده‌های مرسوم
        var parts = normalized.Split('/', '-', '.', ' ');
        if (parts.Length < 3)
        {
            return null;
        }

        if (!int.TryParse(parts[0], out var year) ||
            !int.TryParse(parts[1], out var month) ||
            !int.TryParse(parts[2], out var day))
        {
            return null;
        }

        // اصلاح سال دو رقمی در صورت وجود (مثلا 04 -> 1404)
        if (year < 100)
        {
            year += 1400;
        }

        if (!IsValidJalaliDate(year, month, day))
        {
            return null;
        }

        try
        {
            var dt = Persian.ToDateTime(year, month, day, 0, 0, 0, 0);
            return toUtc ? DateTime.SpecifyKind(dt, DateTimeKind.Utc) : dt;
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    /// <summary>
    /// بررسی صحت روز، ماه و سال در تقویم خورشیدی با پشتیبانی از سال کبیسه
    /// </summary>
    public static bool IsValidJalaliDate(int year, int month, int day)
    {
        if (year < 1200 || year > 1500 || month < 1 || month > 12 || day < 1 || day > 31)
        {
            return false;
        }

        var maxDay = month switch
        {
            <= 6 => 31,
            <= 11 => 30,
            12 => Persian.IsLeapYear(year) ? 30 : 29,
            _ => 31
        };

        return day <= maxDay;
    }

    /// <summary>
    /// تبدیل تاریخ میلادی به فرمت استاندارد رشته شمسی (yyyy/MM/dd) با ارقام انگلیسی
    /// </summary>
    public static string ToJalaliString(DateTime? date, string separator = "/")
    {
        if (!date.HasValue || date.Value == DateTime.MinValue || date.Value.Year < 1700)
        {
            return string.Empty;
        }

        var dt = date.Value;
        try
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0:0000}{1}{2:00}{1}{3:00}",
                Persian.GetYear(dt),
                separator,
                Persian.GetMonth(dt),
                Persian.GetDayOfMonth(dt));
        }
        catch
        {
            return string.Empty;
        }
    }

    /// <summary>
    /// تبدیل تاریخ میلادی به فرمت رشته شمسی با ارقام فارسی (۱۴۰۴/۰۸/۲۵)
    /// </summary>
    public static string ToJalaliStringPersian(DateTime? date, string separator = "/")
    {
        var standard = ToJalaliString(date, separator);
        if (string.IsNullOrEmpty(standard))
        {
            return string.Empty;
        }

        return ToPersianDigits(standard);
    }

    /// <summary>
    /// تبدیل ارقام انگلیسی در یک متن به ارقام فارسی
    /// </summary>
    public static string ToPersianDigits(string? input)
    {
        if (string.IsNullOrEmpty(input))
        {
            return string.Empty;
        }

        return input
            .Replace('0', '۰')
            .Replace('1', '۱')
            .Replace('2', '۲')
            .Replace('3', '۳')
            .Replace('4', '۴')
            .Replace('5', '۵')
            .Replace('6', '۶')
            .Replace('7', '۷')
            .Replace('8', '۸')
            .Replace('9', '۹');
    }

    /// <summary>
    /// قالب‌بندی مبلغ به ریال همراه با جداکننده سه‌رقمی
    /// </summary>
    public static string FormatRial(decimal? amount, bool withUnit = true)
    {
        if (!amount.HasValue) return withUnit ? "۰ ریال" : "0";
        var formatted = amount.Value.ToString("N0", CultureInfo.InvariantCulture);
        return withUnit ? $"{formatted} ریال" : formatted;
    }

    /// <summary>
    /// قالب‌بندی درصد با یک رقم اعشار
    /// </summary>
    public static string FormatPercent(decimal? percent)
    {
        if (!percent.HasValue) return "۰٪";
        return $"{percent.Value:0.##}٪";
    }
}
