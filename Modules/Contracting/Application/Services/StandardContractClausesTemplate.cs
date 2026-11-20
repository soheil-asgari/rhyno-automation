using OfficeAutomation.Modules.Contracting.Application.DTOs;
using OfficeAutomation.Modules.Contracting.Domain.Enums;

namespace OfficeAutomation.Modules.Contracting.Application.Services;

/// <summary>
/// قالب مواد و شرایط عمومی استاندارد پیمان (نشریه شماره ۴۳۱۱ سازمان برنامه و بودجه)
/// </summary>
public static class StandardContractClausesTemplate
{
    public static IReadOnlyList<CreateClauseDto> GetStandard4311Clauses(int contractId)
    {
        return new List<CreateClauseDto>
        {
            new()
            {
                ConstructionContractId = contractId,
                ClauseNumber = "ماده ۱",
                Title = "موضوع و مشخصات پیمان",
                Category = ContractClauseCategory.General,
                FullText = "موضوع پیمان عبارت است از اجرای کامل کلیه عملیات ساختمانی، تأسیساتی و محوطه‌سازی موضوع قرارداد طبق نقشه‌ها، مشخصات فنی عمومی و خصوصی و دستور کارهای ابلاغی مهندس مشاور و کارفرما.",
                ObligationOwner = "پیمانکار",
                SortOrder = 1
            },
            new()
            {
                ConstructionContractId = contractId,
                ClauseNumber = "ماده ۴",
                Title = "مبلغ و مدت اولیه پیمان",
                Category = ContractClauseCategory.Financial,
                FullText = "مبلغ اولیه پیمان بر اساس قیمت‌های پیشنهادی و مدت اجرای کار از تاریخ ابلاغ صورت‌جلسه تحویل زمین به پیمانکار محاسبه و تثبیت می‌گردد.",
                ObligationOwner = "مشترک",
                SortOrder = 4
            },
            new()
            {
                ConstructionContractId = contractId,
                ClauseNumber = "ماده ۱۶",
                Title = "تأییدات و تعهدات پیمانکار در خصوص محل کار و هزینه‌ها",
                Category = ContractClauseCategory.Technical,
                FullText = "پیمانکار تأیید می‌نماید که اسناد و مدارک پیمان را کاملاً مطالعه کرده و از شرایط اقلیمی، دسترسی‌ها، قوانین مالیاتی، عوارض، بیمه کارگری و نرخ مصالح و دستمزد آگاهی کامل دارد.",
                ObligationOwner = "پیمانکار",
                SortOrder = 16
            },
            new()
            {
                ConstructionContractId = contractId,
                ClauseNumber = "ماده ۱۷",
                Title = "تعهدات پرسنلی، ایمنی و انضباط کارگاه",
                Category = ContractClauseCategory.HSE,
                FullText = "پیمانکار موظف است کلیه تدابیر لازم برای بهداشت، ایمنی و حفاظت فنی کارگاه (HSE) را طبق مقررات جاری رعایت نموده و مسئولیت حوادث ناشی از کار به عهده وی می‌باشد.",
                ObligationOwner = "پیمانکار",
                SortOrder = 17
            },
            new()
            {
                ConstructionContractId = contractId,
                ClauseNumber = "ماده ۲۱",
                Title = "حفاظت از کار، اشخاص ثالث و بیمه کارگاه",
                Category = ContractClauseCategory.InsuranceAndTax,
                FullText = "پیمانکار مکلف است موضوع پیمان و تأسیسات کارگاه را در برابر حوادث قهری نزد یکی از شرکت‌های بیمه مجاز بیمه نموده و بیمه‌نامه تمام‌خطر پیمانکاران (CAR) را تسلیم کارفرما نماید.",
                ObligationOwner = "پیمانکار",
                SortOrder = 21
            },
            new()
            {
                ConstructionContractId = contractId,
                ClauseNumber = "ماده ۲۸",
                Title = "تحویل کارگاه به پیمانکار",
                Category = ContractClauseCategory.TimelineAndPenalties,
                FullText = "کارفرما متعهد است محل اجرای کار را بدون معارض و طبق صورت‌جلسه رسمی به پیمانکار تحویل نماید. تاریخ تحویل زمین مبنای رسمی شروع مدت پیمان است.",
                ObligationOwner = "کارفرما",
                SortOrder = 28
            },
            new()
            {
                ConstructionContractId = contractId,
                ClauseNumber = "ماده ۲۹",
                Title = "تغییر مقادیر کار و قیمت‌های جدید (سقف ۲۵ درصد)",
                Category = ContractClauseCategory.Financial,
                FullText = "کارفرما می‌تواند تا سقف ۲۵ درصد مبلغ اولیه پیمان، مقادیر کار را افزایش یا کاهش دهد و پیمانکار موظف به اجرای دستور کارها با همان نرخ‌های اولیه پیمان است.",
                ObligationOwner = "مشترک",
                SortOrder = 29
            },
            new()
            {
                ConstructionContractId = contractId,
                ClauseNumber = "ماده ۳۰",
                Title = "تغییر مدت پیمان و تمدید مدت مجاز",
                Category = ContractClauseCategory.TimelineAndPenalties,
                FullText = "در صورت تأخیر در پرداخت صورت‌وضعیت‌ها یا تغییر احجام، تأخیرات مجاز تعیین شده و با توافق طرفین طی الحاقیه رسمی به مدت پیمان اضافه می‌گردد.",
                ObligationOwner = "مشترک",
                SortOrder = 30
            },
            new()
            {
                ConstructionContractId = contractId,
                ClauseNumber = "ماده ۳۴",
                Title = "تضمین انجام تعهدات",
                Category = ContractClauseCategory.Guarantees,
                FullText = "پیمانکار هنگام امضای قرارداد ضمانت‌نامه بانکی معتبر به میزان ۵ درصد مبلغ اولیه پیمان جهت تضمین انجام تعهدات تسلیم می‌نماید که تا تحویل موقت معتبر خواهد بود.",
                ObligationOwner = "پیمانکار",
                SortOrder = 34
            },
            new()
            {
                ConstructionContractId = contractId,
                ClauseNumber = "ماده ۳۵",
                Title = "تضمین حسن انجام کار (سپرده ۱۰ درصد)",
                Category = ContractClauseCategory.Guarantees,
                FullText = "از هر پرداخت به پیمانکار معادل ۱۰ درصد به عنوان سپرده حسن انجام کار کسر و نزد کارفرما نگهداری می‌شود تا پس از تحویل موقت و قطعی بر اساس مقررات مسترد گردد.",
                ObligationOwner = "کارفرما",
                SortOrder = 35
            },
            new()
            {
                ConstructionContractId = contractId,
                ClauseNumber = "ماده ۳۷",
                Title = "پرداخت‌ها و صورت‌وضعیت‌های موقت ماهانه",
                Category = ContractClauseCategory.Financial,
                FullText = "پیمانکار در پایان هر ماه خورشیدی صورت‌وضعیت موقت کارکرد را تهیه و تسلیم مهندس مشاور می‌نماید و کارفرما ظرف مهلت مقرر پس از کسر کسور قانونی پرداخت را انجام می‌دهد.",
                ObligationOwner = "مشترک",
                SortOrder = 37
            },
            new()
            {
                ConstructionContractId = contractId,
                ClauseNumber = "ماده ۳۸",
                Title = "حق بیمه تأمین اجتماعی و اخذ مفاصاحساب",
                Category = ContractClauseCategory.InsuranceAndTax,
                FullText = "پرداخت آخرین قسط صورت‌وضعیت قطعی و آزادسازی سپرده بیمه ۵ درصدی منوط به ارائه مفاصاحساب قطعی موضوع ماده ۳۸ قانون تأمین اجتماعی از سوی پیمانکار می‌باشد.",
                ObligationOwner = "مشترک",
                SortOrder = 38
            },
            new()
            {
                ConstructionContractId = contractId,
                ClauseNumber = "ماده ۳۹",
                Title = "تحویل موقت کارگاه و پایان عملیات اجرایی",
                Category = ContractClauseCategory.Deliverables,
                FullText = "پس از تکمیل عملیات اجرایی پیمانکار تقاضای تحویل موقت نموده و هیئت تحویل موقت پس از بازدید و تأیید عدم نقص اساسی، صورت‌جلسه تحویل موقت را صادر می‌نماید.",
                ObligationOwner = "مشترک",
                SortOrder = 39
            },
            new()
            {
                ConstructionContractId = contractId,
                ClauseNumber = "ماده ۴۰",
                Title = "تهیه و رسیدگی به صورت‌وضعیت قطعی",
                Category = ContractClauseCategory.Financial,
                FullText = "پیمانکار مکلف است ظرف حداکثر ۳ ماه از تاریخ تحویل موقت، صورت‌وضعیت قطعی کار را به مشاور تسلیم کند تا پس از رسیدگی و تسویه حساب نهایی ملاک عمل قرار گیرد.",
                ObligationOwner = "مشترک",
                SortOrder = 40
            },
            new()
            {
                ConstructionContractId = contractId,
                ClauseNumber = "ماده ۴۱",
                Title = "تحویل قطعی کار پس از دوره تضمین",
                Category = ContractClauseCategory.Deliverables,
                FullText = "پس از انقضای دوره تضمین و رفع کلیه معایب احتمالی با هزینه پیمانکار، کمیسیون تحویل قطعی تشکیل و صورت‌جلسه تحویل قطعی را تنظیم می‌نماید.",
                ObligationOwner = "مشترک",
                SortOrder = 41
            },
            new()
            {
                ConstructionContractId = contractId,
                ClauseNumber = "ماده ۴۶",
                Title = "موارد و ترتیبات فسخ پیمان",
                Category = ContractClauseCategory.TimelineAndPenalties,
                FullText = "در صورت تأخیر غیرمجاز بیش از حد مجاز، تعطیلی خودسرانه کارگاه، واگذاری بدون مجوز به غیر یا ورشکستگی پیمانکار، کارفرما حق فسخ پیمان را خواهد داشت.",
                ObligationOwner = "کارفرما",
                SortOrder = 46
            },
            new()
            {
                ConstructionContractId = contractId,
                ClauseNumber = "ماده ۴۸",
                Title = "خاتمه پیمان به تشخیص کارفرما",
                Category = ContractClauseCategory.General,
                FullText = "هرگاه قبل از اتمام عملیات کارفرما تصمیم به خاتمه پیمان بگیرد، مراتب را کتباً ابلاغ و کارهای انجام‌شده طبق ماده ۴۸ اندازه‌گیری و تسویه حساب می‌گردد.",
                ObligationOwner = "کارفرما",
                SortOrder = 48
            },
            new()
            {
                ConstructionContractId = contractId,
                ClauseNumber = "ماده ۵۳",
                Title = "حل و فصل اختلافات و داوری",
                Category = ContractClauseCategory.General,
                FullText = "هرگونه اختلاف ناشی از اجرای پیمان ابتدا از طریق مذاکره و سازش، و در صورت عدم حصول توافق از طریق مراجع قانونی و شورای عالی فنی حل و فصل خواهد شد.",
                ObligationOwner = "مشترک",
                SortOrder = 53
            }
        };
    }
}
