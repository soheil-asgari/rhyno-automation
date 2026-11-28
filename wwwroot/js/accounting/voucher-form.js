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
                var canSave = totals.isBalanced && !state.saving;
                totalsEls.saveBtn.classList.toggle('is-disabled', !canSave);
                totalsEls.saveBtn.setAttribute('aria-disabled', canSave ? 'false' : 'true');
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

        bindAction('save', function () { save(false); });
        bindAction('saveAndNew', function () { save(true); });
        bindAction('reset', resetForm);
        bindAction('print', function () { root.print(); });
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

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', init);
    } else {
        init();
    }
})(typeof window !== 'undefined' ? window : globalThis);
