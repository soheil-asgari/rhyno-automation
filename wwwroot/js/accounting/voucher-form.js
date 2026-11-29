/**
 * Rhyno ERP — Accounting Document (Journal Entry) screen controller.
 *
 * Wires the store, grid, header form, totals bar and hierarchy panel together.
 * All DOM interaction lives in small helpers; business rules live in utils.
 */
(function (root) {
    'use strict';

    var NS = root.RhynoAccounting;
    var Utils = NS.Utils;
    var Service = NS.Service;

    function qs(sel, ctx) { return (ctx || document).querySelector(sel); }
    function qsa(sel, ctx) { return Array.prototype.slice.call((ctx || document).querySelectorAll(sel)); }

    function toast(message, tone) {
        if (root.AppUI && typeof root.AppUI.toast === 'function') {
            root.AppUI.toast(message, tone || 'primary');
        } else {
            // Minimal fallback so the screen never fails silently.
            var el = document.createElement('div');
            el.className = 'acc-toast acc-toast-' + (tone || 'primary');
            el.textContent = message;
            document.body.appendChild(el);
            setTimeout(function () { el.remove(); }, 3500);
        }
    }

    function init() {
        var rootEl = qs('#accountingDocument');
        if (!rootEl) return;

        var store = NS.createStore();
        var documentId = Number(rootEl.getAttribute('data-document-id')) || null;
        var grid = null;
        var dirtyGuardBound = false;

        // ── Header field bindings ───────────────────────────────────
        var fields = {
            voucherDate: qs('[data-field="voucherDate"]', rootEl),
            journalTypeId: qs('[data-field="journalTypeId"]', rootEl),
            referenceNo: qs('[data-field="referenceNo"]', rootEl),
            description: qs('[data-field="description"]', rootEl)
        };

        Object.keys(fields).forEach(function (key) {
            var el = fields[key];
            if (!el) return;
            el.addEventListener('input', function () {
                var value = key === 'journalTypeId' ? (Number(el.value) || null) : el.value;
                store.setHeaderField(key, value);
            });
            el.addEventListener('change', function () {
                var value = key === 'journalTypeId' ? (Number(el.value) || null) : el.value;
                store.setHeaderField(key, value);
            });
        });

        if (fields.voucherDate && NS.attachDatePicker) {
            NS.attachDatePicker(fields.voucherDate);
        }

        // Normalise typed Jalali dates to YYYY/MM/DD on blur.
        if (fields.voucherDate) {
            fields.voucherDate.addEventListener('blur', function () {
                var raw = fields.voucherDate.value;
                if (!raw) return;
                var formatted = Utils.formatJalali(raw);
                if (formatted && formatted !== raw) {
                    fields.voucherDate.value = formatted;
                    store.setHeaderField('voucherDate', formatted);
                }
            });
        }

        // Inline error display
        function renderHeaderErrors(errors) {
            qsa('[data-error-for]', rootEl).forEach(function (el) {
                var key = el.getAttribute('data-error-for');
                var hasError = !!errors[key];
                el.hidden = !hasError;
                if (hasError) {
                    el.textContent = headerErrorMessage(errors[key]);
                }
            });
            qsa('[data-field]', rootEl).forEach(function (el) {
                var key = el.getAttribute('data-field');
                el.classList.toggle('is-invalid', !!errors[key]);
                el.setAttribute('aria-invalid', errors[key] ? 'true' : 'false');
            });
        }

        function headerErrorMessage(code) {
            switch (code) {
                case 'required': return 'این فیلد الزامی است.';
                case 'invalid': return 'تاریخ معتبر نیست.';
                case 'tooFewLines': return 'حداقل دو سطر با مبلغ لازم است.';
                case 'unbalanced': return 'سند تراز نیست.';
                default: return 'مقدار نامعتبر است.';
            }
        }

        // ── Totals bar ──────────────────────────────────────────────
        var totalsEls = {
            debit: qs('[data-total="debit"]', rootEl),
            credit: qs('[data-total="credit"]', rootEl),
            difference: qs('[data-total="difference"]', rootEl),
            status: qs('[data-total="status"]', rootEl),
            saveBtn: qs('[data-action="save"]', rootEl)
        };

        function renderTotals(state) {
            var totals = Utils.computeTotals(state.lines);
            if (totalsEls.debit) totalsEls.debit.textContent = Utils.formatAmountFa(totals.debit) || '۰';
            if (totalsEls.credit) totalsEls.credit.textContent = Utils.formatAmountFa(totals.credit) || '۰';
            if (totalsEls.difference) {
                totalsEls.difference.textContent = Utils.formatAmountFa(Math.abs(totals.difference)) || '۰';
            }
            if (totalsEls.status) {
                totalsEls.status.classList.toggle('is-balanced', totals.isBalanced);
                totalsEls.status.classList.toggle('is-unbalanced', !totals.isBalanced);
                totalsEls.status.textContent = totals.isBalanced ? 'تراز است' : 'تراز نیست';
            }
            if (totalsEls.saveBtn) {
                // Stay clickable while unbalanced so the click explains what is wrong.
                totalsEls.saveBtn.classList.toggle('is-disabled', !!state.saving);
                totalsEls.saveBtn.setAttribute('aria-disabled', state.saving ? 'true' : 'false');
            }
        }

        // ── Hierarchy panel ─────────────────────────────────────────
        var hierarchyEls = {
            group: qs('[data-hierarchy="group"]', rootEl),
            general: qs('[data-hierarchy="general"]', rootEl),
            subsidiary: qs('[data-hierarchy="subsidiary"]', rootEl),
            level5: qs('[data-hierarchy="level5"]', rootEl),
            level6: qs('[data-hierarchy="level6"]', rootEl),
            level7: qs('[data-hierarchy="level7"]', rootEl)
        };

        function renderHierarchy(lineId) {
            var line = store.getLine(lineId) || store.getState().lines[0];
            if (!line) return;
            function set(el, value) { if (el) el.textContent = value || '—'; }
            set(hierarchyEls.group, line.groupCode ? line.groupCode + ' - ' + line.groupName : '');
            set(hierarchyEls.general, line.generalCode ? line.generalCode + ' - ' + line.generalName : '');
            set(hierarchyEls.subsidiary, line.accountCode ? line.accountCode + ' - ' + line.accountName : '');
            set(hierarchyEls.level5, line.level5);
            set(hierarchyEls.level6, line.level6);
            set(hierarchyEls.level7, line.level7);
        }

        // ── Grid ────────────────────────────────────────────────────
        var gridHost = qs('#documentLinesGrid', rootEl);
        if (gridHost) {
            grid = NS.createLinesGrid(gridHost, store, {
                onHierarchyChange: renderHierarchy
            });
        }

        // ── Global state render ─────────────────────────────────────
        store.subscribe(function (state) {
            renderTotals(state);
            renderHeaderErrors(state.headerErrors);

            // Keep read-only header inputs in sync
            var docNoEl = qs('[data-readonly="documentNo"]', rootEl);
            if (docNoEl) docNoEl.value = state.document.documentNo || '[جدید]';
            var dailyEl = qs('[data-readonly="dailyNo"]', rootEl);
            if (dailyEl) dailyEl.value = state.document.dailyNo ? Utils.toPersianDigits(state.document.dailyNo) : 'خودکار';
            var issuerEl = qs('[data-readonly="issuer"]', rootEl);
            if (issuerEl) issuerEl.value = state.document.issuer || '';

            if (fields.voucherDate && document.activeElement !== fields.voucherDate) fields.voucherDate.value = state.document.voucherDate || '';
            if (fields.referenceNo && document.activeElement !== fields.referenceNo) fields.referenceNo.value = state.document.referenceNo || '';
            if (fields.description && document.activeElement !== fields.description) fields.description.value = state.document.description || '';
            if (fields.journalTypeId && document.activeElement !== fields.journalTypeId && state.document.journalTypeId) {
                fields.journalTypeId.value = String(state.document.journalTypeId);
            }

            // Dirty guard
            if (state.dirty && !dirtyGuardBound) {
                dirtyGuardBound = true;
                root.addEventListener('beforeunload', beforeUnload);
            }
        });

        function beforeUnload(e) {
            if (!store.getState().dirty) return;
            e.preventDefault();
            e.returnValue = '';
            return '';
        }

        // ── Toolbar actions ─────────────────────────────────────────
        function bindAction(name, handler) {
            qsa('[data-action="' + name + '"]', rootEl).forEach(function (btn) {
                btn.addEventListener('click', function (e) {
                    e.preventDefault();
                    handler(btn);
                });
            });
        }

        function buildPayload() {
            var state = store.getState();
            var lines = state.lines
                .filter(function (l) { return Utils.parseAmount(l.debit) || Utils.parseAmount(l.credit); })
                .map(function (l) {
                    return {
                        subsidiaryAccountId: l.subsidiaryAccountId,
                        floatingDetailAccountId: l.floatingDetailAccountId || null,
                        debitAmount: Utils.parseAmount(l.debit),
                        creditAmount: Utils.parseAmount(l.credit),
                        narration: l.description || ''
                    };
                });
            return {
                voucherDate: state.document.voucherDate,
                journalTypeId: state.document.journalTypeId,
                description: state.document.description,
                referenceNo: state.document.referenceNo,
                lines: lines
            };
        }

        function save(andNew) {
            var state = store.getState();
            if (state.saving) return;
            var result = store.validate();
            if (!result.isValid) {
                if (result.headerErrors.balance) {
                    toast('سند تراز نیست. اختلاف: ' + Utils.formatAmountFa(Math.abs(result.totals.difference)) + ' ریال', 'danger');
                } else if (result.headerErrors.lines) {
                    toast('حداقل دو سطر با مبلغ لازم است.', 'danger');
                } else {
                    toast('لطفاً خطاهای مشخص‌شده را برطرف کنید.', 'danger');
                }
                var firstErrorRow = Object.keys(result.lineErrors)[0];
                if (firstErrorRow && grid) grid.focusCell(firstErrorRow, 'account');
                return;
            }

            store.setSaving(true);
            var payload = buildPayload();
            // Editing an existing voucher must update in place (PUT) so the
            // voucher Id and sequence number are preserved; POST is create-only.
            var isEdit = !!state.document.id;
            var request = isEdit
                ? Service.updateDocument(state.document.id, payload)
                : Service.saveDocument(payload);

            request.then(function (data) {
                store.setSaving(false);
                store.markClean();
                toast(isEdit
                    ? 'سند با موفقیت به‌روزرسانی شد. شماره: ' + (data.voucherNo || data.id || '')
                    : 'سند با موفقیت ذخیره شد. شماره: ' + (data.voucherNo || data.id || ''), 'success');
                if (andNew) {
                    resetForm();
                    loadDefaults();
                } else if (!isEdit && data.id) {
                    // Adopt the created identity so a follow-up save updates
                    // the same voucher instead of creating a duplicate.
                    store.setHeaderField('id', data.id, true);
                    store.setHeaderField('documentNo', data.voucherNo || String(data.id), true);
                    store.markClean();
                    if (root.history && root.history.replaceState) {
                        root.history.replaceState({}, '', '/Finance/Vouchers/Edit/' + data.id);
                    }
                }
            }).catch(function (err) {
                store.setSaving(false);
                toast(err.message || 'خطا در ذخیره سند', 'danger');
            });
        }

        function resetForm() {
            var state = store.getState();
            if (state.dirty && !root.confirm('تغییرات ذخیره‌نشده از بین می‌رود. ادامه می‌دهید؟')) return;
            store.reset();
            loadDefaults();
            toast('فرم بازنشانی شد.', 'info');
        }

        // ── Formal print form ───────────────────────────────────────
        var ONES = ['', 'یک', 'دو', 'سه', 'چهار', 'پنج', 'شش', 'هفت', 'هشت', 'نه'];
        var TEENS = ['ده', 'یازده', 'دوازده', 'سیزده', 'چهارده', 'پانزده', 'شانزده', 'هفده', 'هجده', 'نوزده'];
        var TENS = ['', '', 'بیست', 'سی', 'چهل', 'پنجاه', 'شصت', 'هفتاد', 'هشتاد', 'نود'];
        var HUNDREDS = ['', 'صد', 'دویست', 'سیصد', 'چهارصد', 'پانصد', 'ششصد', 'هفتصد', 'هشتصد', 'نهصد'];
        var SCALES = ['', ' هزار', ' میلیون', ' میلیارد'];

        function threeDigitsToWords(n) {
            var parts = [];
            var h = Math.floor(n / 100), rest = n % 100;
            if (h) parts.push(HUNDREDS[h]);
            if (rest >= 10 && rest < 20) parts.push(TEENS[rest - 10]);
            else {
                var t = Math.floor(rest / 10), o = rest % 10;
                if (t) parts.push(TENS[t]);
                if (o) parts.push(ONES[o]);
            }
            return parts.join(' و ');
        }

        function amountToWords(value) {
            var n = Math.floor(Math.abs(Utils.parseAmount(value) || 0));
            if (!n) return 'صفر';
            var groups = [];
            while (n > 0) { groups.push(n % 1000); n = Math.floor(n / 1000); }
            var words = [];
            for (var i = groups.length - 1; i >= 0; i--) {
                if (groups[i]) words.push(threeDigitsToWords(groups[i]) + SCALES[i]);
            }
            return words.join(' و ') + ' ریال';
        }

        function printVoucher() {
            var state = store.getState();
            var doc = state.document;
            var totals = Utils.computeTotals(state.lines);
            var journalName = '';
            (state.journalTypes || []).forEach(function (t) {
                if (String(t.id) === String(doc.journalTypeId)) journalName = t.name;
            });
            var rows = state.lines.filter(function (l) {
                return Utils.parseAmount(l.debit) || Utils.parseAmount(l.credit) || l.accountCode;
            });
            if (!rows.length) { toast('سندی برای چاپ وجود ندارد.', 'danger'); return; }

            var esc = Utils.escapeHtml;
            var rowHtml = rows.map(function (l, i) {
                var account = (l.accountCode ? l.accountCode + ' - ' + l.accountName : '') +
                    (l.floatingCode ? ' / ' + l.floatingCode + ' ' + (l.floatingName || '') : '');
                return '<tr>' +
                    '<td class="c">' + Utils.toPersianDigits(i + 1) + '</td>' +
                    '<td>' + esc(l.generalCode ? l.generalCode + ' - ' + l.generalName : '') + '</td>' +
                    '<td>' + esc(account) + '</td>' +
                    '<td>' + esc(l.description || '') + '</td>' +
                    '<td class="n">' + (l.debit ? esc(l.debit) : '') + '</td>' +
                    '<td class="n">' + (l.credit ? esc(l.credit) : '') + '</td>' +
                    '</tr>';
            }).join('');

            var html = '<!DOCTYPE html><html lang="fa" dir="rtl"><head><meta charset="utf-8">' +
                '<title>چاپ سند حسابداری</title><style>' +
                '@page { size: A4; margin: 12mm 10mm; }' +
                '* { box-sizing: border-box; }' +
                'body { font-family: "Vazirmatn", Tahoma, "Segoe UI", sans-serif; color: #111; margin: 0; font-size: 11.5px; }' +
                '.sheet { border: 2px solid #1a1a1a; border-radius: 4px; padding: 14px 16px; }' +
                '.phead { display: flex; justify-content: space-between; align-items: center; border-bottom: 2px solid #1a1a1a; padding-bottom: 8px; }' +
                '.phead .title { font-size: 17px; font-weight: 800; letter-spacing: 1px; }' +
                '.phead .brand { font-size: 11px; color: #444; }' +
                '.meta { width: 100%; border-collapse: collapse; margin-top: 10px; }' +
                '.meta td, .meta th { border: 1px solid #333; padding: 4px 8px; font-size: 11.5px; }' +
                '.meta th { background: #eef1f5; width: 110px; font-weight: 700; white-space: nowrap; }' +
                '.lines { width: 100%; border-collapse: collapse; margin-top: 10px; table-layout: fixed; }' +
                '.lines th, .lines td { border: 1px solid #333; padding: 4px 6px; text-align: right; vertical-align: top; word-wrap: break-word; }' +
                '.lines th { background: #e8ecf2; font-weight: 700; font-size: 11px; }' +
                '.lines .c { text-align: center; width: 32px; }' +
                '.lines .n { text-align: left; direction: ltr; white-space: nowrap; width: 100px; font-variant-numeric: tabular-nums; }' +
                '.lines tfoot td { background: #f3f5f8; font-weight: 800; }' +
                '.words { border: 1px solid #333; border-top: none; padding: 5px 8px; font-size: 11px; }' +
                '.words b { font-weight: 700; }' +
                '.signs { display: flex; margin-top: 22px; gap: 10px; }' +
                '.signs > div { flex: 1; border: 1px solid #333; border-radius: 3px; text-align: center; padding-bottom: 42px; }' +
                '.signs h4 { margin: 6px 0 0; font-size: 11.5px; font-weight: 700; background: #eef1f5; border-bottom: 1px solid #333; padding: 4px; }' +
                '.signs .cap { font-size: 9.5px; color: #555; margin-top: 4px; }' +
                '.foot { margin-top: 10px; font-size: 9.5px; color: #555; display: flex; justify-content: space-between; }' +
                '</style></head><body>' +
                '<div class="sheet">' +
                '<div class="phead">' +
                '<div class="brand">سامانه مالی و حسابداری ریـــنو</div>' +
                '<div class="title">سند حسابداری</div>' +
                '<div class="brand">' + esc(journalName || 'سند') + '</div>' +
                '</div>' +
                '<table class="meta"><tbody>' +
                '<tr><th>شماره سند</th><td>' + Utils.toPersianDigits(doc.documentNo || '—') + '</td>' +
                '<th>شماره روزنامه</th><td>' + Utils.toPersianDigits(doc.dailyNo || '—') + '</td>' +
                '<th>تاریخ سند</th><td>' + Utils.toPersianDigits(doc.voucherDate || '—') + '</td></tr>' +
                '<tr><th>نوع سند</th><td>' + esc(journalName || '—') + '</td>' +
                '<th>تنظیم‌کننده</th><td>' + esc(doc.issuer || '—') + '</td>' +
                '<th>پیوست</th><td>' + esc(doc.referenceNo || 'ندارد') + '</td></tr>' +
                '</tbody></table>' +
                '<table class="lines"><thead><tr>' +
                '<th class="c">ردیف</th><th>گروه / کل</th><th>معین / تفصیلی</th><th>شرح آرتیکل</th><th class="n">بدهکار</th><th class="n">بستانکار</th>' +
                '</tr></thead><tbody>' + rowHtml + '</tbody>' +
                '<tfoot><tr>' +
                '<td class="c">جمع</td><td colspan="3"></td>' +
                '<td class="n">' + (Utils.formatAmount(totals.debit) || '0') + '</td>' +
                '<td class="n">' + (Utils.formatAmount(totals.credit) || '0') + '</td>' +
                '</tr></tfoot></table>' +
                '<div class="words">مبلغ به حروف: <b>' + esc(amountToWords(totals.debit)) + '</b>' +
                (totals.isBalanced ? '' : ' — <span style="color:#b00;font-weight:700">سند تراز نیست</span>') + '</div>' +
                '<div class="signs">' +
                '<div><h4>تنظیم‌کننده</h4><div class="cap">نام و امضا</div></div>' +
                '<div><h4>بررسی‌کننده</h4><div class="cap">نام و امضا</div></div>' +
                '<div><h4>تأییدکننده</h4><div class="cap">نام و امضا</div></div>' +
                '</div>' +
                '<div class="foot"><span>تاریخ چاپ: ' + Utils.toPersianDigits(Utils.todayJalali()) + '</span>' +
                '<span>تهیه‌شده توسط سامانه ریـنو</span></div>' +
                '</div></body></html>';

            var w = root.open('', '_blank');
            if (!w) { toast('پنجره چاپ مسدود شده است.', 'danger'); return; }
            w.document.write(html);
            w.document.close();
            w.focus();
            w.addEventListener('load', function () { w.print(); });
            setTimeout(function () { try { w.print(); } catch (e) { /* already printing */ } }, 350);
        }

        bindAction('save', function () { save(false); });
        bindAction('saveAndNew', function () { save(true); });
        bindAction('reset', resetForm);
        bindAction('print', printVoucher);
        bindAction('addRow', function () { if (grid) grid.addRow(); });
        bindAction('deleteRow', function () { if (grid) grid.deleteRows(); });
        bindAction('moveUp', function () { if (grid) grid.moveUp(); });
        bindAction('moveDown', function () { if (grid) grid.moveDown(); });
        bindAction('copy', function () { if (grid && grid.copy()) toast('سطر کپی شد.', 'info'); });
        bindAction('cut', function () { if (grid && grid.cut()) toast('سطر بریده شد.', 'info'); });
        bindAction('paste', function () { if (grid && grid.paste()) toast('سطر چسبانده شد.', 'success'); });
        bindAction('duplicate', function () { if (grid) grid.duplicate(); });
        bindAction('focusGrid', function () { if (grid) grid.focusFirst(); });
        bindAction('bookmark', function (btn) {
            btn.classList.toggle('is-active');
            toast(btn.classList.contains('is-active') ? 'نشانه‌گذاری شد.' : 'نشانه‌گذاری برداشته شد.', 'info');
        });
        bindAction('help', function () {
            toast('Enter: سطر بعدی • Insert: سطر جدید • Ctrl+D: تکثیر • Ctrl+C/V: کپی/چسباندن', 'info');
        });

        // Sub-tabs
        qsa('[data-tab]', rootEl).forEach(function (btn) {
            btn.addEventListener('click', function () {
                var target = btn.getAttribute('data-tab');
                qsa('[data-tab]', rootEl).forEach(function (b) {
                    b.classList.toggle('is-active', b === btn);
                    b.setAttribute('aria-selected', b === btn ? 'true' : 'false');
                });
                qsa('[data-tab-panel]', rootEl).forEach(function (panel) {
                    panel.hidden = panel.getAttribute('data-tab-panel') !== target;
                });
            });
        });

        // Keyboard shortcuts
        document.addEventListener('keydown', function (e) {
            if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 's') {
                e.preventDefault();
                save(false);
            }
        });

        // ── Bootstrap data ──────────────────────────────────────────
        function loadDefaults() {
            Service.getDefaults().then(function (data) {
                store.setHeaderField('voucherDate', data.todayJalali || Utils.todayJalali(), true);
                store.setHeaderField('issuer', data.issuer || '', true);
                store.setHeaderField('dailyNo', data.nextDailyNo || null, true);
                store.setHeaderField('documentNo', data.documentNo || null, true);
                store.markClean();
            }).catch(function () {
                store.setHeaderField('voucherDate', Utils.todayJalali(), true);
                store.markClean();
            });
        }

        function loadJournalTypes() {
            Service.getJournalTypes().then(function (list) {
                store.setJournalTypes(list);
                if (fields.journalTypeId) {
                    fields.journalTypeId.innerHTML = '<option value="">انتخاب نوع سند…</option>' +
                        (list || []).map(function (t) {
                            return '<option value="' + t.id + '">' + Utils.escapeHtml(t.name) + '</option>';
                        }).join('');
                    var state = store.getState();
                    if (state.document.journalTypeId) {
                        fields.journalTypeId.value = String(state.document.journalTypeId);
                    } else {
                        var general = (list || []).filter(function (t) {
                            return (t.code || '').toUpperCase() === 'GENERAL';
                        })[0] || (list || [])[0];
                        if (general) {
                            fields.journalTypeId.value = String(general.id);
                            store.setHeaderField('journalTypeId', general.id, true);
                        }
                    }
                }
            }).catch(function () {
                toast('خطا در دریافت انواع سند', 'danger');
            });
        }

        function loadExisting(id) {
            Service.getDocument(id).then(function (data) {
                var lines = (data.lines || []).map(function (l) {
                    return {
                        id: Utils.uid('line'),
                        subsidiaryAccountId: l.subsidiaryAccountId,
                        accountCode: l.subsidiaryCode || '',
                        accountName: l.subsidiaryName || '',
                        groupCode: l.groupCode || '',
                        groupName: l.groupName || '',
                        generalCode: l.generalCode || '',
                        generalName: l.generalName || '',
                        floatingDetailAccountId: l.floatingDetailAccountId,
                        floatingCode: l.floatingCode || '',
                        floatingName: l.floatingName || '',
                        description: l.narration || '',
                        debit: l.debitAmount ? Utils.formatAmount(l.debitAmount) : '',
                        credit: l.creditAmount ? Utils.formatAmount(l.creditAmount) : ''
                    };
                });
                store.loadDocument({
                    id: data.id,
                    documentNo: data.voucherNo,
                    dailyNo: data.sequenceNumber,
                    voucherDate: data.voucherDate,
                    issuer: data.issuedBy,
                    journalTypeId: data.journalTypeId,
                    referenceNo: data.referenceNo,
                    description: data.description
                }, lines);
                if (fields.journalTypeId) fields.journalTypeId.value = String(data.journalTypeId || '');
                renderHierarchy(store.getState().activeLineId);
            }).catch(function (err) {
                toast(err.message || 'خطا در بارگذاری سند', 'danger');
            });
        }

        loadJournalTypes();
        if (documentId) {
            loadExisting(documentId);
        } else {
            store.setHeaderField('voucherDate', Utils.todayJalali(), true);
            loadDefaults();
        }

        renderHierarchy(store.getState().activeLineId);
        renderTotals(store.getState());
    }

    // On shell pages the static copy is replaced by an iframe tab; bind only
    // when we are that iframe (or a plain full-page render / print view).
    var isShellHost = window.top === window.self && !!document.getElementById('rhynoWorkspace');
    if (!isShellHost) {
        if (document.readyState === 'loading') {
            document.addEventListener('DOMContentLoaded', init);
        } else {
            init();
        }
    }
})(typeof window !== 'undefined' ? window : globalThis);
