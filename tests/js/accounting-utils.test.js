/**
 * Unit tests for wwwroot/js/accounting/utils.js
 * Run with: `npm test` (uses the built-in node:test runner).
 */
'use strict';

const test = require('node:test');
const assert = require('node:assert');
const path = require('node:path');

const Utils = require(path.join(__dirname, '..', '..', 'wwwroot', 'js', 'accounting', 'utils.js'));

test('toEnglishDigits converts Persian and Arabic-Indic digits', () => {
    assert.strictEqual(Utils.toEnglishDigits('۱۲۳۴۵۶۷۸۹۰'), '1234567890');
    assert.strictEqual(Utils.toEnglishDigits('١٢٣'), '123');
    assert.strictEqual(Utils.toEnglishDigits('مبلغ ۱٬۲۰۰'), 'مبلغ ۱٬۲۰۰'.replace(/۱/g, '1').replace(/۲/g, '2').replace(/۰/g, '0'));
});

test('toPersianDigits converts ASCII digits', () => {
    assert.strictEqual(Utils.toPersianDigits('1404/01/01'), '۱۴۰۴/۰۱/۰۱');
});

test('parseAmount strips separators, signs and decimals', () => {
    assert.strictEqual(Utils.parseAmount('1,234,567'), 1234567);
    assert.strictEqual(Utils.parseAmount('۱٬۲۳۴'), 1234);
    assert.strictEqual(Utils.parseAmount('-500'), 500);
    assert.strictEqual(Utils.parseAmount('12.75'), 1275);
    assert.strictEqual(Utils.parseAmount(''), 0);
    assert.strictEqual(Utils.parseAmount(null), 0);
    assert.strictEqual(Utils.parseAmount('abc'), 0);
});

test('parseAmount always returns integers (no floating point artefacts)', () => {
    // Decimal points are stripped, so amounts stay integer Rials.
    assert.strictEqual(Utils.parseAmount('0.1'), 1);
    assert.strictEqual(Utils.parseAmount('10.5'), 105);
    assert.strictEqual(Utils.parseAmount('0.1') + Utils.parseAmount('0.2'), 3);
    assert.ok(Number.isInteger(Utils.parseAmount('9,999,999,999')));
    assert.ok(Number.isInteger(Utils.parseAmount('123456789012345678')));
});

test('formatAmount adds thousand separators', () => {
    assert.strictEqual(Utils.formatAmount(0), '');
    assert.strictEqual(Utils.formatAmount(1234567), '1,234,567');
    assert.strictEqual(Utils.formatAmount('۱۲۳۴'), '1,234');
});

test('formatAmountFa renders Persian digits', () => {
    assert.strictEqual(Utils.formatAmountFa(1234), '۱,۲۳۴');
});

test('computeTotals reports balanced state', () => {
    const balanced = Utils.computeTotals([{ debit: '1,000', credit: '' }, { debit: '', credit: '1000' }]);
    assert.strictEqual(balanced.debit, 1000);
    assert.strictEqual(balanced.credit, 1000);
    assert.strictEqual(balanced.difference, 0);
    assert.strictEqual(balanced.isBalanced, true);

    const unbalanced = Utils.computeTotals([{ debit: '1,000', credit: '' }, { debit: '', credit: '900' }]);
    assert.strictEqual(unbalanced.difference, 100);
    assert.strictEqual(unbalanced.isBalanced, false);

    const empty = Utils.computeTotals([]);
    assert.strictEqual(empty.isBalanced, false, 'empty document must not be considered balanced');
});

test('validateLine flags missing account and dual amounts', () => {
    assert.deepStrictEqual(Utils.validateLine({ debit: '', credit: '' }), [], 'blank row is allowed');
    assert.ok(Utils.validateLine({ debit: '100', credit: '', subsidiaryAccountId: null }).includes('account'));
    assert.ok(Utils.validateLine({ debit: '100', credit: '100', subsidiaryAccountId: 5 }).includes('both'));
    assert.deepStrictEqual(Utils.validateLine({ debit: '100', credit: '', subsidiaryAccountId: 5 }), []);
});

test('validateDocument enforces header, line count and balance', () => {
    const doc = { voucherDate: '1404/01/01', journalTypeId: 1 };
    const lines = [
        { id: 'a', subsidiaryAccountId: 1, debit: '500', credit: '' },
        { id: 'b', subsidiaryAccountId: 2, debit: '', credit: '500' }
    ];
    const ok = Utils.validateDocument(doc, lines);
    assert.strictEqual(ok.isValid, true);
    assert.strictEqual(ok.totals.isBalanced, true);

    const missingDate = Utils.validateDocument({ journalTypeId: 1 }, lines);
    assert.strictEqual(missingDate.headerErrors.voucherDate, 'required');
    assert.strictEqual(missingDate.isValid, false);

    const badDate = Utils.validateDocument({ voucherDate: '1404/13/40', journalTypeId: 1 }, lines);
    assert.strictEqual(badDate.headerErrors.voucherDate, 'invalid');

    const noType = Utils.validateDocument({ voucherDate: '1404/01/01' }, lines);
    assert.strictEqual(noType.headerErrors.journalTypeId, 'required');

    const oneLine = Utils.validateDocument(doc, [{ id: 'a', subsidiaryAccountId: 1, debit: '500', credit: '' }]);
    assert.strictEqual(oneLine.headerErrors.lines, 'tooFewLines');

    const unbalanced = Utils.validateDocument(doc, [
        { id: 'a', subsidiaryAccountId: 1, debit: '500', credit: '' },
        { id: 'b', subsidiaryAccountId: 2, debit: '', credit: '400' }
    ]);
    assert.strictEqual(unbalanced.headerErrors.balance, 'unbalanced');
});

test('Jalali conversion round-trips known dates', () => {
    // 2025-03-21 is 1404/01/01
    assert.deepStrictEqual(Utils.toJalali(2025, 3, 21), { year: 1404, month: 1, day: 1 });
    assert.deepStrictEqual(Utils.toGregorian(1404, 1, 1), { year: 2025, month: 3, day: 21 });
    // 2024-03-20 is 1403/01/01
    assert.deepStrictEqual(Utils.toJalali(2024, 3, 20), { year: 1403, month: 1, day: 1 });
});

test('isValidJalali validates ranges', () => {
    assert.strictEqual(Utils.isValidJalali('1404/01/01'), true);
    assert.strictEqual(Utils.isValidJalali('۱۴۰۴/۱۲/۲۹'), true);
    assert.strictEqual(Utils.isValidJalali('1404/13/01'), false);
    assert.strictEqual(Utils.isValidJalali('1404/01/32'), false);
    assert.strictEqual(Utils.isValidJalali('nope'), false);
    assert.strictEqual(Utils.isValidJalali(''), false);
});

test('formatJalali normalises digits and padding', () => {
    assert.strictEqual(Utils.formatJalali('۱۴۰۴/۱/۵'), '1404/01/05');
});

test('todayJalali returns a valid Jalali date string', () => {
    const today = Utils.todayJalali(new Date(2025, 2, 21));
    assert.strictEqual(today, '1404/01/01');
});

test('escapeHtml neutralises markup', () => {
    var AMP = '&' + 'amp;';
    var LT = '&' + 'lt;';
    var GT = '&' + 'gt;';
    var QUOT = '&' + 'quot;';
    var APOS = '&' + '#39;';
    var expected = LT + 'script' + GT + QUOT + 'x' + QUOT + LT + '/script' + GT;
    assert.strictEqual(Utils.escapeHtml('<script>"x"</script>'), expected);
    assert.strictEqual(Utils.escapeHtml('a&b'), 'a' + AMP + 'b');
    assert.strictEqual(Utils.escapeHtml("it's"), 'it' + APOS + 's');
});

test('uid returns unique ids', () => {
    const a = Utils.uid('line');
    const b = Utils.uid('line');
    assert.notStrictEqual(a, b);
    assert.ok(a.startsWith('line_'));
});
