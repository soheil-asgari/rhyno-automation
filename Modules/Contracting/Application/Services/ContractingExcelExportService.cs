using ClosedXML.Excel;
using OfficeAutomation.Modules.Contracting.Application.DTOs;
using OfficeAutomation.Modules.Contracting.Domain.Entities;
using OfficeAutomation.Modules.Contracting.Domain.Enums;

namespace OfficeAutomation.Modules.Contracting.Application.Services;

/// <summary>
/// پیاده‌سازی سرویس گزارش‌گیری اکسل استاندارد با ClosedXML و پشتیبانی کامل از RTL فارسی
/// </summary>
public class ContractingExcelExportService : IContractingExcelExportService
{
    private readonly IContractingService _contractingService;
    private readonly IContractInsuranceCreditService _insuranceCreditService;

    public ContractingExcelExportService(
        IContractingService contractingService,
        IContractInsuranceCreditService insuranceCreditService)
    {
        _contractingService = contractingService;
        _insuranceCreditService = insuranceCreditService;
    }

    public async Task<byte[]> ExportInsuranceCardexAsync(int contractId, CancellationToken ct = default)
    {
        var contract = await _contractingService.GetContractByIdAsync(contractId, ct);
        if (contract == null)
        {
            throw new InvalidOperationException($"قرارداد پیمانکاری با شناسه {contractId} یافت نشد.");
        }

        var creditSummary = await _insuranceCreditService.GetCreditSummaryAsync(contractId, ct);
        var insuranceEntries = await _insuranceCreditService.GetInsuranceEntriesAsync(contractId, ct);
        var statements = await _contractingService.GetProgressStatementsAsync(contractId, ct);

        using var wb = new XLWorkbook();
        wb.Style.Font.FontName = "Tahoma";
        wb.Style.Font.FontSize = 10;

        // ═════════════════════════════════════════════════════════════════
        // برگه ۱: خلاصه مشخصات و تفکیک مالی و قانونی پیمان
        // ═════════════════════════════════════════════════════════════════
        BuildSummarySheet(wb, contract, creditSummary);

        // ═════════════════════════════════════════════════════════════════
        // برگه ۲: کاردکس لیست‌های ماهانه بیمه و مانده اعتبار ۶.۶٪
        // ═════════════════════════════════════════════════════════════════
        BuildInsuranceLedgerSheet(wb, contract, creditSummary, insuranceEntries);

        // ═════════════════════════════════════════════════════════════════
        // برگه ۳: صورت‌وضعیت‌های کارکرد و مغایرت‌های راهکاران
        // ═════════════════════════════════════════════════════════════════
        BuildStatementsSheet(wb, contract, statements);

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private void BuildSummarySheet(XLWorkbook wb, ContractDetailDto contract, ContractInsuranceCreditSummaryDto credit)
    {
        var ws = wb.Worksheets.Add("خلاصه پیمان و تفکیک مالی");
        ws.RightToLeft = true;

        // هدر بنر بالا
        ws.Range("A1:G1").Merge().Value = "کاردکس مدیریتی مشخصات، ضرایب قانونی و اعتبارات بیمه پیمانکاری ساختمانی";
        ws.Range("A1:G1").Style.Font.Bold = true;
        ws.Range("A1:G1").Style.Font.FontSize = 13;
        ws.Range("A1:G1").Style.Font.FontColor = XLColor.White;
        ws.Range("A1:G1").Style.Fill.BackgroundColor = XLColor.FromHtml("#1E3A8A");
        ws.Range("A1:G1").Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        ws.Range("A1:G1").Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        ws.Row(1).Height = 35;

        ws.Range("A2:G2").Merge().Value = "سامانه اتوماسیون اداری و مالی راینو — ماژول پایش بیمه ماده ۳۸ و کنترل کسورات قانونی";
        ws.Range("A2:G2").Style.Font.FontSize = 9;
        ws.Range("A2:G2").Style.Font.Italic = true;
        ws.Range("A2:G2").Style.Font.FontColor = XLColor.FromHtml("#475569");
        ws.Range("A2:G2").Style.Fill.BackgroundColor = XLColor.FromHtml("#F1F5F9");
        ws.Range("A2:G2").Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        ws.Row(2).Height = 20;

        int row = 4;

        // بخش اول: مشخصات عمومی و هویتی
        CreateSectionHeader(ws, row, "الف) مشخصات عمومی و هویتی پیمان", "#2563EB");
        row++;

        SetDataPair(ws, row, "عنوان و موضوع پیمان:", contract.Title, "A", "B", "C", "G");
        row++;
        SetField(ws, row, 1, "شماره قرارداد:", contract.ContractNumber, 2);
        SetField(ws, row, 3, "نام پروژه:", contract.ProjectName, 4);
        SetField(ws, row, 5, "کارفرما:", contract.EmployerName, 6);
        row++;
        SetField(ws, row, 1, "کد کارگاه تأمین اجتماعی:", contract.WorkshopCode, 2);
        SetField(ws, row, 3, "کد ردیف پیمان:", contract.ContractRowCode, 4);
        SetField(ws, row, 5, "وضعیت پیمان:", contract.Status.ToString(), 6);
        row++;
        SetField(ws, row, 1, "کد تفصیلی راهکاران:", contract.RahkaranDetailCode ?? "-", 2);
        SetField(ws, row, 3, "کد قرارداد راهکاران:", contract.RahkaranContractCode ?? "-", 4);
        SetField(ws, row, 5, "محل اجرای پروژه:", contract.ProjectLocation ?? "-", 6);
        row += 2;

        // بخش دوم: تاریخ‌ها و مدت پیمان
        CreateSectionHeader(ws, row, "ب) تاریخ‌ها و مواعد زمانی (شمسی)", "#0D9488");
        row++;
        SetField(ws, row, 1, "تاریخ ابلاغ / امضا:", ContractingDateHelper.ToJalaliString(contract.SignDate), 2);
        SetField(ws, row, 3, "تاریخ تحویل زمین:", ContractingDateHelper.ToJalaliString(contract.LandHandoverDate), 4);
        SetField(ws, row, 5, "مدت اولیه پیمان:", $"{contract.InitialDurationDays ?? 0} روز", 6);
        row++;
        SetField(ws, row, 1, "تاریخ پایان اولیه:", ContractingDateHelper.ToJalaliString(contract.InitialEndDate), 2);
        SetField(ws, row, 3, "تاریخ پایان مؤثر:", ContractingDateHelper.ToJalaliString(credit.EffectiveEndDate), 4);
        SetField(ws, row, 5, "روزهای باقیمانده:", $"{credit.RemainingDays} روز", 6);
        row++;
        SetField(ws, row, 1, "وضعیت سلامت زمانی:", credit.TimeHealthStatus.ToString(), 2);
        row += 2;

        // بخش سوم: تفکیک مبالغ و ضرایب قانونی
        CreateSectionHeader(ws, row, "ج) مبالغ، ضرایب قانونی و ماشین‌حساب مالی پیمان", "#D97706");
        row++;
        SetCurrencyField(ws, row, 1, "مبلغ اولیه قرارداد:", contract.InitialContractAmount, 2);
        SetCurrencyField(ws, row, 3, "تغییرات الحاقیه‌ها:", contract.ApprovedAmendmentsDelta, 4);
        SetCurrencyField(ws, row, 5, "مبلغ مؤثر نهایی پیمان:", contract.EffectiveContractAmount, 6);
        row++;
        SetCurrencyField(ws, row, 1, $"سهم بیمه پیمانکار ({contract.ContractorInsuranceRate}٪):", contract.ContractorInsuranceAmount, 2);
        SetCurrencyField(ws, row, 3, $"سهم بیمه کارفرما ({contract.EmployerInsuranceRate}٪):", contract.EmployerInsuranceAmount, 4);
        SetCurrencyField(ws, row, 5, $"سقف کل بیمه قرارداد ({contract.TotalInsuranceRate}٪):", contract.TotalInsuranceCeilingAmount, 6);
        row++;
        SetCurrencyField(ws, row, 1, $"سپرده حسن انجام کار ({contract.GoodPerformanceRetentionRate}٪):", contract.GoodPerformanceRetentionAmount, 2);
        SetCurrencyField(ws, row, 3, $"مالیات بر ارزش افزوده ({contract.VatRate}٪):", contract.VatAmount, 4);
        SetCurrencyField(ws, row, 5, "جمع کل قرارداد با مالیات:", contract.TotalAmountWithVat, 6);
        row++;
        SetCurrencyField(ws, row, 1, $"پیش‌پرداخت ({contract.AdvancePaymentRate}٪):", contract.AdvancePaymentAmount, 2);
        SetCurrencyField(ws, row, 3, "خالص تخمینی دریافتی:", contract.TotalAmountWithVat - contract.GoodPerformanceRetentionAmount - contract.ContractorInsuranceAmount, 4);
        row += 2;

        // بخش چهارم: وضعیت پایش اعتبار بیمه و تحلیل Burn-Rate
        CreateSectionHeader(ws, row, "د) پایش اعتبار ریالی بیمه ماده ۳۸ و تعادل مصرف (Burn-Rate)", "#7C3AED");
        row++;
        SetCurrencyField(ws, row, 1, "سقف مصوب بیمه:", credit.TotalInsuranceCeilingAmount, 2);
        SetCurrencyField(ws, row, 3, "کل بیمه مصرف‌شده:", credit.TotalUsedInsuranceAmount, 4);
        SetCurrencyField(ws, row, 5, "مانده اعتبار ریالی بیمه:", credit.RemainingInsuranceCredit, 6);
        row++;
        SetField(ws, row, 1, "درصد مصرف اعتبار بیمه:", $"{credit.RialUsagePercent:N1}٪", 2);
        SetField(ws, row, 3, "پیشرفت مالی صورت‌وضعیت‌ها:", $"{credit.FinancialProgressPercent:N1}٪", 4);
        SetField(ws, row, 5, "وضعیت سلامت اعتبار بیمه:", credit.HealthStatus.ToString(), 6);
        row++;
        SetField(ws, row, 1, "وضعیت تعادل سوخت بیمه:", credit.IsInsurancePacingAhead ? "نامتعادل (مصرف بیمه سریع‌تر از پیشرفت)" : "طبیعی و متعادل", 2);
        SetField(ws, row, 3, "مفاصاحساب ماده ۳۸:", contract.HasArticle38Clearance ? $"اخذ شده (نامه شماره {contract.ClearanceNumber} مورخ {contract.ClearanceDateShamsi})" : "در انتظار تسویه", 4);

        ws.Columns().AdjustToContents(15.0, 45.0);
    }

    private void BuildInsuranceLedgerSheet(XLWorkbook wb, ContractDetailDto contract, ContractInsuranceCreditSummaryDto credit, List<ContractInsuranceEntry> insuranceEntries)
    {
        var ws = wb.Worksheets.Add("کاردکس اعتبارات بیمه");
        ws.RightToLeft = true;

        ws.Range("A1:K1").Merge().Value = "دفتر کل لیست‌های ماهانه بیمه تأمین اجتماعی (کاردکس ماده ۳۸)";
        ws.Range("A1:K1").Style.Font.Bold = true;
        ws.Range("A1:K1").Style.Font.FontSize = 12;
        ws.Range("A1:K1").Style.Font.FontColor = XLColor.White;
        ws.Range("A1:K1").Style.Fill.BackgroundColor = XLColor.FromHtml("#1E40AF");
        ws.Range("A1:K1").Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        ws.Row(1).Height = 32;

        ws.Range("A2:K2").Merge().Value = $"پروژه: {contract.ProjectName} | کد کارگاه: {contract.WorkshopCode} | ردیف پیمان: {contract.ContractRowCode} | سقف کل بیمه: {credit.TotalInsuranceCeilingAmount:N0} ریال";
        ws.Range("A2:K2").Style.Font.FontSize = 9;
        ws.Range("A2:K2").Style.Fill.BackgroundColor = XLColor.FromHtml("#EFF6FF");
        ws.Range("A2:K2").Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        ws.Row(2).Height = 20;

        var headers = new[]
        {
            "ردیف", "سال/دوره", "ماه", "شماره فیش/رسید", "تعداد نفرات",
            "مجموع دستمزد مشمول (ریال)", "مبلغ بیمه ابرازی (ریال)",
            "مانده سقف پس از ثبت (ریال)", "درصد مصرف تجمعی", "وضعیت پرداخت", "تاریخ پرداخت"
        };

        int headerRow = 4;
        for (int i = 0; i < headers.Length; i++)
        {
            var cell = ws.Cell(headerRow, i + 1);
            cell.Value = headers[i];
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontSize = 9;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#DBEAFE");
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        }
        ws.Row(headerRow).Height = 25;

        var entries = insuranceEntries.OrderBy(e => e.JalaliYear).ThenBy(e => e.JalaliMonth).ToList();
        decimal cumulativeUsed = 0;
        int rowIdx = 5;

        for (int i = 0; i < entries.Count; i++)
        {
            var e = entries[i];
            cumulativeUsed += e.DeclaredInsuranceAmount;
            decimal remaining = contract.TotalInsuranceCeilingAmount - cumulativeUsed;
            decimal usagePercent = contract.TotalInsuranceCeilingAmount > 0
                ? Math.Round((cumulativeUsed / contract.TotalInsuranceCeilingAmount) * 100m, 2)
                : 0m;

            ws.Cell(rowIdx, 1).Value = i + 1;
            ws.Cell(rowIdx, 2).Value = e.JalaliYear;
            ws.Cell(rowIdx, 3).Value = GetMonthName(e.JalaliMonth);
            ws.Cell(rowIdx, 4).Value = e.ListReceiptNumber ?? "-";
            ws.Cell(rowIdx, 5).Value = e.InsuredPersonnelCount;

            ws.Cell(rowIdx, 6).Value = e.TotalInsurableWages;
            ws.Cell(rowIdx, 6).Style.NumberFormat.Format = "#,##0";

            ws.Cell(rowIdx, 7).Value = e.DeclaredInsuranceAmount;
            ws.Cell(rowIdx, 7).Style.NumberFormat.Format = "#,##0";
            ws.Cell(rowIdx, 7).Style.Font.Bold = true;

            ws.Cell(rowIdx, 8).Value = remaining;
            ws.Cell(rowIdx, 8).Style.NumberFormat.Format = "#,##0";
            if (remaining < 0)
            {
                ws.Cell(rowIdx, 8).Style.Font.FontColor = XLColor.Red;
            }

            ws.Cell(rowIdx, 9).Value = $"{usagePercent:N1}٪";
            ws.Cell(rowIdx, 10).Value = e.Status.ToString();
            ws.Cell(rowIdx, 11).Value = ContractingDateHelper.ToJalaliString(e.PaidDate);

            for (int col = 1; col <= 11; col++)
            {
                ws.Cell(rowIdx, col).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                if (col == 1 || col == 2 || col == 3 || col == 4 || col == 5 || col == 9 || col == 10 || col == 11)
                {
                    ws.Cell(rowIdx, col).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                }
            }

            if (i % 2 == 1)
            {
                ws.Range(rowIdx, 1, rowIdx, 11).Style.Fill.BackgroundColor = XLColor.FromHtml("#F8FAFC");
            }

            rowIdx++;
        }

        // سطر مجموع کل
        if (entries.Count > 0)
        {
            ws.Cell(rowIdx, 1).Value = "مجموع";
            ws.Range(rowIdx, 1, rowIdx, 4).Merge();
            ws.Cell(rowIdx, 1).Style.Font.Bold = true;
            ws.Cell(rowIdx, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            ws.Cell(rowIdx, 5).FormulaA1 = $"SUM(E5:E{rowIdx - 1})";
            ws.Cell(rowIdx, 5).Style.Font.Bold = true;

            ws.Cell(rowIdx, 6).FormulaA1 = $"SUM(F5:F{rowIdx - 1})";
            ws.Cell(rowIdx, 6).Style.NumberFormat.Format = "#,##0";
            ws.Cell(rowIdx, 6).Style.Font.Bold = true;

            ws.Cell(rowIdx, 7).FormulaA1 = $"SUM(G5:G{rowIdx - 1})";
            ws.Cell(rowIdx, 7).Style.NumberFormat.Format = "#,##0";
            ws.Cell(rowIdx, 7).Style.Font.Bold = true;

            ws.Cell(rowIdx, 8).Value = contract.TotalInsuranceCeilingAmount - cumulativeUsed;
            ws.Cell(rowIdx, 8).Style.NumberFormat.Format = "#,##0";
            ws.Cell(rowIdx, 8).Style.Font.Bold = true;

            ws.Range(rowIdx, 1, rowIdx, 11).Style.Fill.BackgroundColor = XLColor.FromHtml("#E2E8F0");
            ws.Range(rowIdx, 1, rowIdx, 11).Style.Border.OutsideBorder = XLBorderStyleValues.Medium;
        }

        ws.Columns().AdjustToContents(12.0, 35.0);
    }

    private void BuildStatementsSheet(XLWorkbook wb, ContractDetailDto contract, List<ContractProgressStatementDto> statements)
    {
        var ws = wb.Worksheets.Add("صورت‌وضعیت‌ها و مغایرت‌ها");
        ws.RightToLeft = true;

        ws.Range("A1:K1").Merge().Value = "گزارش صورت‌وضعیت‌های کارکرد و مغایرت‌یابی کسورات قانونی راهکاران";
        ws.Range("A1:K1").Style.Font.Bold = true;
        ws.Range("A1:K1").Style.Font.FontSize = 12;
        ws.Range("A1:K1").Style.Font.FontColor = XLColor.White;
        ws.Range("A1:K1").Style.Fill.BackgroundColor = XLColor.FromHtml("#059669");
        ws.Range("A1:K1").Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        ws.Row(1).Height = 32;

        ws.Range("A2:K2").Merge().Value = $"پروژه: {contract.ProjectName} | کارفرما: {contract.EmployerName} | کد تفصیلی راهکاران: {contract.RahkaranDetailCode ?? "-"}";
        ws.Range("A2:K2").Style.Font.FontSize = 9;
        ws.Range("A2:K2").Style.Fill.BackgroundColor = XLColor.FromHtml("#ECFDF5");
        ws.Range("A2:K2").Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        ws.Row(2).Height = 20;

        var headers = new[]
        {
            "ردیف", "شماره صورت‌وضعیت", "نوع", "سیستم مبدا", "تاریخ کارکرد",
            "مبلغ تاییدشده خالص (ریال)", "سپرده حسن انجام کار ۱۰٪ (ریال)",
            "مالیات ارزش افزوده ۱۰٪ (ریال)", "سپرده بیمه کارفرما ۵٪ (ریال)",
            "وضعیت تطبیق با راهکاران", "شرح مغایرت کسورات"
        };

        int headerRow = 4;
        for (int i = 0; i < headers.Length; i++)
        {
            var cell = ws.Cell(headerRow, i + 1);
            cell.Value = headers[i];
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontSize = 9;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#A7F3D0");
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        }
        ws.Row(headerRow).Height = 25;

        var statementList = statements.OrderBy(s => s.StatementDate).ToList();
        int rowIdx = 5;

        for (int i = 0; i < statementList.Count; i++)
        {
            var s = statementList[i];
            ws.Cell(rowIdx, 1).Value = i + 1;
            ws.Cell(rowIdx, 2).Value = s.StatementNumber;
            ws.Cell(rowIdx, 3).Value = s.StatementType;
            ws.Cell(rowIdx, 4).Value = s.SourceSystem;
            ws.Cell(rowIdx, 5).Value = ContractingDateHelper.ToJalaliString(s.StatementDate);

            ws.Cell(rowIdx, 6).Value = s.ApprovedAmount;
            ws.Cell(rowIdx, 6).Style.NumberFormat.Format = "#,##0";
            ws.Cell(rowIdx, 6).Style.Font.Bold = true;

            ws.Cell(rowIdx, 7).Value = s.RetentionDeductionAmount;
            ws.Cell(rowIdx, 7).Style.NumberFormat.Format = "#,##0";

            ws.Cell(rowIdx, 8).Value = s.VatAmount;
            ws.Cell(rowIdx, 8).Style.NumberFormat.Format = "#,##0";

            ws.Cell(rowIdx, 9).Value = s.EmployerInsuranceWithheldAmount;
            ws.Cell(rowIdx, 9).Style.NumberFormat.Format = "#,##0";

            var discrepancyCell = ws.Cell(rowIdx, 10);
            if (s.HasDiscrepancy)
            {
                discrepancyCell.Value = "مغایرت دارد";
                discrepancyCell.Style.Font.Bold = true;
                discrepancyCell.Style.Font.FontColor = XLColor.FromHtml("#991B1B");
                discrepancyCell.Style.Fill.BackgroundColor = XLColor.FromHtml("#FEE2E2");
            }
            else
            {
                discrepancyCell.Value = "تطبیق کامل";
                discrepancyCell.Style.Font.FontColor = XLColor.FromHtml("#065F46");
                discrepancyCell.Style.Fill.BackgroundColor = XLColor.FromHtml("#D1FAE5");
            }

            ws.Cell(rowIdx, 11).Value = s.DiscrepancyNotes ?? "-";

            for (int col = 1; col <= 11; col++)
            {
                ws.Cell(rowIdx, col).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                if (col == 1 || col == 2 || col == 3 || col == 4 || col == 5 || col == 10)
                {
                    ws.Cell(rowIdx, col).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                }
            }

            rowIdx++;
        }

        // سطر مجموع
        if (statements.Count > 0)
        {
            ws.Cell(rowIdx, 1).Value = "مجموع";
            ws.Range(rowIdx, 1, rowIdx, 5).Merge();
            ws.Cell(rowIdx, 1).Style.Font.Bold = true;
            ws.Cell(rowIdx, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            ws.Cell(rowIdx, 6).FormulaA1 = $"SUM(F5:F{rowIdx - 1})";
            ws.Cell(rowIdx, 6).Style.NumberFormat.Format = "#,##0";
            ws.Cell(rowIdx, 6).Style.Font.Bold = true;

            ws.Cell(rowIdx, 7).FormulaA1 = $"SUM(G5:G{rowIdx - 1})";
            ws.Cell(rowIdx, 7).Style.NumberFormat.Format = "#,##0";
            ws.Cell(rowIdx, 7).Style.Font.Bold = true;

            ws.Cell(rowIdx, 8).FormulaA1 = $"SUM(H5:H{rowIdx - 1})";
            ws.Cell(rowIdx, 8).Style.NumberFormat.Format = "#,##0";
            ws.Cell(rowIdx, 8).Style.Font.Bold = true;

            ws.Cell(rowIdx, 9).FormulaA1 = $"SUM(I5:I{rowIdx - 1})";
            ws.Cell(rowIdx, 9).Style.NumberFormat.Format = "#,##0";
            ws.Cell(rowIdx, 9).Style.Font.Bold = true;

            ws.Range(rowIdx, 1, rowIdx, 11).Style.Fill.BackgroundColor = XLColor.FromHtml("#E2E8F0");
            ws.Range(rowIdx, 1, rowIdx, 11).Style.Border.OutsideBorder = XLBorderStyleValues.Medium;
        }

        ws.Columns().AdjustToContents(12.0, 40.0);
    }

    private static void CreateSectionHeader(IXLWorksheet ws, int row, string title, string colorHex)
    {
        var range = ws.Range($"A{row}:G{row}");
        range.Merge();
        range.Value = title;
        range.Style.Font.Bold = true;
        range.Style.Font.FontSize = 10;
        range.Style.Font.FontColor = XLColor.White;
        range.Style.Fill.BackgroundColor = XLColor.FromHtml(colorHex);
        range.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        range.Style.Alignment.Indent = 1;
        ws.Row(row).Height = 22;
    }

    private static void SetField(IXLWorksheet ws, int row, int labelCol, string label, string value, int valCol)
    {
        var lblCell = ws.Cell(row, labelCol);
        lblCell.Value = label;
        lblCell.Style.Font.FontSize = 9;
        lblCell.Style.Font.FontColor = XLColor.FromHtml("#64748B");
        lblCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;

        var valCell = ws.Cell(row, valCol);
        valCell.Value = value;
        valCell.Style.Font.Bold = true;
        valCell.Style.Font.FontSize = 9;
        valCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
    }

    private static void SetCurrencyField(IXLWorksheet ws, int row, int labelCol, string label, decimal value, int valCol)
    {
        var lblCell = ws.Cell(row, labelCol);
        lblCell.Value = label;
        lblCell.Style.Font.FontSize = 9;
        lblCell.Style.Font.FontColor = XLColor.FromHtml("#64748B");
        lblCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;

        var valCell = ws.Cell(row, valCol);
        valCell.Value = value;
        valCell.Style.NumberFormat.Format = "#,##0";
        valCell.Style.Font.Bold = true;
        valCell.Style.Font.FontSize = 9;
        valCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
    }

    private static void SetDataPair(IXLWorksheet ws, int row, string label, string value, string lCol1, string lCol2, string vCol1, string vCol2)
    {
        var lbl = ws.Range($"{lCol1}{row}:{lCol2}{row}").Merge();
        lbl.Value = label;
        lbl.Style.Font.FontSize = 9;
        lbl.Style.Font.FontColor = XLColor.FromHtml("#64748B");

        var val = ws.Range($"{vCol1}{row}:{vCol2}{row}").Merge();
        val.Value = value;
        val.Style.Font.Bold = true;
        val.Style.Font.FontSize = 9;
    }

    private static string GetMonthName(int month) => month switch
    {
        1 => "فروردین",
        2 => "اردیبهشت",
        3 => "خرداد",
        4 => "تیر",
        5 => "مرداد",
        6 => "شهریور",
        7 => "مهر",
        8 => "آبان",
        9 => "آذر",
        10 => "دی",
        11 => "بهمن",
        12 => "اسفند",
        _ => month.ToString()
    };
}
