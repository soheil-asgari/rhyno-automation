/**
 * Rhyno ERP — Accounting utilities
 * Pure, side-effect-free helpers shared by the voucher form, the lines grid
 * and the account picker. Exposed as `window.RhynoAccounting.Utils` and also
 * exported via CommonJS so they can be unit-tested with `node --test`.
 */
(function (root, factory) {
    'use strict';
    var api = factory();
    if (typeof module === 'object' && module.exports) {
        module.exports = api;
    }
    root.RhynoAccounting = root.RhynoAccounting || {};
    root.RhynoAccounting.Utils = api;
})(typeof globalThis !== 'undefined' ? globalThis : this, function () {
    'use strict';

    var PERSIAN_DIGITS = '۰۱۲۳۴۵۶۷۸۹';
    var ARABIC_DIGITS = '٠١٢٣٤٥٦٧٨٩';

    /** Convert Persian/Arabic-Indic digits to ASCII digits. */
    function toEnglishDigits(value) {
        if (value === null || value === undefined) return '';
        return String(value)
            .replace(/[۰-۹]/g, function (d) { return String(PERSIAN_DIGITS.indexOf(d)); })
            .replace(/[٠-٩]/g, function (d) { return String(ARABIC_DIGITS.indexOf(d)); });
    }

    /** Convert ASCII digits to Persian digits (for display only). */
    function toPersianDigits(value) {
        return String(value === null || value === undefined ? '' : value)
            .replace(/[0-9]/g, function (d) { return PERSIAN_DIGITS.charAt(Number(d)); });
    }

    /**
     * Strip everything that is not a digit (no sign, no decimal point).
     * Rial amounts are integers, so this also prevents negative values and
     * floating point artefacts.
     */
    function normalizeAmountInput(value) {
        return toEnglishDigits(value).replace(/[^\d]/g, '');
    }

    /** Parse a user-entered amount into a non-negative integer (Rials). */
    function parseAmount(value) {
        var digits = normalizeAmountInput(value);
        if (!digits) return 0;
        // Guard against absurdly long input that would exceed safe integers.
        if (digits.length > 15) digits = digits.slice(0, 15);
        return parseInt(digits, 10);
    }

    /** Format an integer amount with thousand separators (ASCII digits). */
    function formatAmount(value) {
        var n = typeof value === 'number' ? value : parseAmount(value);
        if (!n) return '';
        return String(Math.trunc(n)).replace(/\B(?=(\d{3})+(?!\d))/g, ',');
    }

    /** Format an integer amount with thousand separators using Persian digits. */
    function formatAmountFa(value) {
        return toPersianDigits(formatAmount(value));
    }

    /** Sum debit/credit totals and report the balance state. */
    function computeTotals(lines) {
        var debit = 0;
        var credit = 0;
        (lines || []).forEach(function (line) {
            debit += parseAmount(line && line.debit);
            credit += parseAmount(line && line.credit);
        });
        var difference = debit - credit;
        return {
            debit: debit,
            credit: credit,
            difference: difference,
            isBalanced: difference === 0 && debit > 0
        };
    }

    /**
     * Validate a single line. Returns an array of field error keys
     * (empty array means the line is valid).
     */
    function validateLine(line, index) {
        var errors = [];
        if (!line) return ['empty'];
        var debit = parseAmount(line.debit);
        var credit = parseAmount(line.credit);
        var isEmpty = !debit && !credit;

        // Blank trailing rows are allowed; they are simply ignored on save.
        if (isEmpty) return errors;

        if (!line.subsidiaryAccountId) errors.push('account');
        if (debit > 0 && credit > 0) errors.push('both');
        if (line.error) errors.push(line.error);
        return errors;
    }

    /** Validate the whole document. Returns a map of problems. */
    function validateDocument(doc, lines) {
        var headerErrors = {};
        if (!doc || !doc.voucherDate) headerErrors.voucherDate = 'required';
        else if (!isValidJalali(doc.voucherDate)) headerErrors.voucherDate = 'invalid';
        if (!doc || !doc.journalTypeId) headerErrors.journalTypeId = 'required';

        var lineErrors = {};
        var usable = 0;
        (lines || []).forEach(function (line, index) {
            var errs = validateLine(line, index);
            if (errs.length) lineErrors[line.id || index] = errs;
            if (parseAmount(line.debit) || parseAmount(line.credit)) usable++;
        });

        var totals = computeTotals(lines);
        if (usable < 2) headerErrors.lines = 'tooFewLines';
        if (usable > 0 && !totals.isBalanced) headerErrors.balance = 'unbalanced';

        return {
            headerErrors: headerErrors,
            lineErrors: lineErrors,
            totals: totals,
            isValid: Object.keys(headerErrors).length === 0 && Object.keys(lineErrors).length === 0
        };
    }

    // ── Jalali (Shamsi) helpers ──────────────────────────────────────────
    var JALALI_MONTHS = [
        'فروردین', 'اردیبهشت', 'خرداد', 'تیر', 'مرداد', 'شهریور',
        'مهر', 'آبان', 'آذر', 'دی', 'بهمن', 'اسفند'
    ];

    function div(a, b) { return Math.floor(a / b); }

    /** Gregorian -> Jalali (no external dependency). */
    function toJalali(gy, gm, gd) {
        var g_d_m = [0, 31, 59, 90, 120, 151, 181, 212, 243, 273, 304, 334];
        var jy = gy <= 1600 ? 0 : 979;
        gy -= gy <= 1600 ? 621 : 1600;
        var gy2 = gm > 2 ? gy + 1 : gy;
        var days = (365 * gy) + div(gy2 + 3, 4) - div(gy2 + 99, 100) + div(gy2 + 399, 400)
            - 80 + gd + g_d_m[gm - 1];
        jy += 33 * div(days, 12053);
        days %= 12053;
        jy += 4 * div(days, 1461);
        days %= 1461;
        if (days > 365) {
            jy += div(days - 1, 365);
            days = (days - 1) % 365;
        }
        var jm = days < 186 ? 1 + div(days, 31) : 7 + div(days - 186, 30);
        var jd = 1 + (days < 186 ? days % 31 : (days - 186) % 30);
        return { year: jy, month: jm, day: jd };
    }

    /** Jalali -> Gregorian. */
    function toGregorian(jy, jm, jd) {
        var gy = jy <= 979 ? 621 : 1600;
        jy -= jy <= 979 ? 0 : 979;
        var days = (365 * jy) + (div(jy, 33) * 8) + div((jy % 33) + 3, 4) + 78 + jd
            + (jm < 7 ? (jm - 1) * 31 : ((jm - 7) * 30) + 186);
        gy += 400 * div(days, 146097);
        days %= 146097;
        if (days > 36524) {
            gy += 100 * div(--days, 36524);
            days %= 36524;
            if (days >= 365) days++;
        }
        gy += 4 * div(days, 1461);
        days %= 1461;
        if (days > 365) {
            gy += div(days - 1, 365);
            days = (days - 1) % 365;
        }
        var gd = days + 1;
        var sal_a = [0, 31, (gy % 4 === 0 && gy % 100 !== 0) || gy % 400 === 0 ? 29 : 28,
            31, 30, 31, 30, 31, 31, 30, 31, 30, 31];
        var gm = 1;
        for (; gm <= 12; gm++) {
            if (gd <= sal_a[gm]) break;
            gd -= sal_a[gm];
        }
        return { year: gy, month: gm, day: gd };
    }

    function pad2(n) { return n < 10 ? '0' + n : String(n); }

    /** Today's date as `YYYY/MM/DD` in the Jalali calendar. */
    function todayJalali(now) {
        var d = now || new Date();
        var j = toJalali(d.getFullYear(), d.getMonth() + 1, d.getDate());
        return j.year + '/' + pad2(j.month) + '/' + pad2(j.day);
    }

    function parseJalali(value) {
        var parts = toEnglishDigits(value).split('/');
        if (parts.length !== 3) return null;
        var y = parseInt(parts[0], 10);
        var m = parseInt(parts[1], 10);
        var d = parseInt(parts[2], 10);
        if (!y || !m || !d) return null;
        return { year: y, month: m, day: d };
    }

    function isValidJalali(value) {
        var p = parseJalali(value);
        if (!p) return false;
        if (p.year < 1200 || p.year > 1700) return false;
        if (p.month < 1 || p.month > 12) return false;
        var maxDay = p.month <= 6 ? 31 : (p.month <= 11 ? 30 : 30);
        return p.day >= 1 && p.day <= maxDay;
    }

    function formatJalali(value) {
        var p = parseJalali(value);
        if (!p) return '';
        return p.year + '/' + pad2(p.month) + '/' + pad2(p.day);
    }

    function jalaliMonthName(month) {
        return JALALI_MONTHS[(month || 1) - 1] || '';
    }

    // ── Misc ────────────────────────────────────────────────────────────
    function debounce(fn, wait) {
        var timer = null;
        return function () {
            var args = arguments;
            var ctx = this;
            clearTimeout(timer);
            timer = setTimeout(function () { fn.apply(ctx, args); }, wait);
        };
    }

    var ESCAPE_MAP = {
        '&': '&' + 'amp;',
        '<': '&' + 'lt;',
        '>': '&' + 'gt;',
        '"': '&' + 'quot;',
        "'": '&' + '#39;'
    };

    function escapeHtml(value) {
        return String(value === null || value === undefined ? '' : value)
            .replace(/[&<>"']/g, function (ch) { return ESCAPE_MAP[ch]; });
    }

    function uid(prefix) {
        return (prefix || 'row') + '_' + Date.now().toString(36) + '_' + Math.random().toString(36).slice(2, 7);
    }

    return {
        toEnglishDigits: toEnglishDigits,
        toPersianDigits: toPersianDigits,
        normalizeAmountInput: normalizeAmountInput,
        parseAmount: parseAmount,
        formatAmount: formatAmount,
        formatAmountFa: formatAmountFa,
        computeTotals: computeTotals,
        validateLine: validateLine,
        validateDocument: validateDocument,
        toJalali: toJalali,
        toGregorian: toGregorian,
        todayJalali: todayJalali,
        parseJalali: parseJalali,
        isValidJalali: isValidJalali,
        formatJalali: formatJalali,
        jalaliMonthName: jalaliMonthName,
        JALALI_MONTHS: JALALI_MONTHS.slice(),
        debounce: debounce,
        escapeHtml: escapeHtml,
        uid: uid
    };
});
