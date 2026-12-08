/**
 * Rhyno ERP — DocumentLinesGrid
 *
 * Inline-editable, keyboard-first journal lines grid.
 *
 * Features: sticky header, row hover/active, cell focus ring, multi-select
 * (Ctrl/Shift), Tab/Enter navigation, Enter on last cell appends a row,
 * Insert/Delete, duplicate, move up/down, copy/cut/paste, debit XOR credit,
 * thousand separators with Persian/English digit normalisation.
 *
 * The grid reconciles DOM rows against store state instead of re-rendering
 * everything, so focus and scroll position survive updates (200+ rows).
 */
(function (root) {
    'use strict';

    var Utils = root.RhynoAccounting.Utils;
    var Service = root.RhynoAccounting.Service;

    var COLUMNS = [
        { key: 'index', label: '#', cls: 'col-index', editable: false },
        { key: 'select', label: '', cls: 'col-select', editable: false },
        { key: 'account', label: 'کد معین', cls: 'col-account', editable: true },
        { key: 'level5', label: 'سطح ۴ (تفصیلی)', cls: 'col-l5', editable: true },
        { key: 'level6', label: 'سطح ۵', cls: 'col-l6', editable: true },
        { key: 'level7', label: 'سطح ۶', cls: 'col-l7', editable: true },
        { key: 'description', label: 'شرح آرتیکل', cls: 'col-desc', editable: true },
        { key: 'debit', label: 'بدهکار', cls: 'col-debit', editable: true },
        { key: 'credit', label: 'بستانکار', cls: 'col-credit', editable: true }
    ];

    function createGrid(host, store, options) {
        options = options || {};
        var onHierarchyChange = options.onHierarchyChange || function () {};
        var onCreatePicker = options.createPicker || root.RhynoAccounting.createAccountPicker;

        host.innerHTML =
            '<div class="dg-scroll" tabindex="-1">' +
            '  <table class="dg-table" role="grid" aria-label="سطرهای سند">' +
            '    <colgroup>' + COLUMNS.map(function (c) {
                return '<col data-col="' + c.key + '" class="' + c.cls + '">';
            }).join('') +
            '    </colgroup>' +
            '    <thead><tr>' +
            COLUMNS.map(function (c) {
                return '<th class="' + c.cls + '" data-col="' + c.key + '" scope="col">' + c.label +
                    '<span class="dg-resizer" data-resize="' + c.key + '" title="تغییر اندازه ستون"></span></th>';
            }).join('') +
            '    </tr></thead>' +
            '    <tbody></tbody>' +
            '    <tfoot><tr>' +
            COLUMNS.map(function (c) {
                // Same data-col as the header/body cells so column alignment is measurable.
                var attrs = ' data-col="' + c.key + '"' +
                    (c.key === 'debit' ? ' data-rowtotal="debit"' :
                     c.key === 'credit' ? ' data-rowtotal="credit"' :
                     c.key === 'account' ? ' data-rowlabel' : '');
                return '<td class="' + c.cls + '"' + attrs + '></td>';
            }).join('') +
            '    </tr></tfoot>' +
            '  </table>' +
            '</div>';

        var scrollEl = host.querySelector('.dg-scroll');
        var tbody = host.querySelector('tbody');
        var labelCell = host.querySelector('[data-rowlabel]');
        if (labelCell) labelCell.textContent = 'جمع';
        var rowMap = {};      // lineId -> { tr, cells }
        var pickers = {};     // lineId -> accountPicker
        var detailPickers = {}; // lineId -> floating detail picker
        var lastClickedId = null;

        // ── Column resizing ─────────────────────────────────────────
        var STORAGE_KEY = 'accVoucherColWidthsV2';
        var cols = {};
        host.querySelectorAll('colgroup col').forEach(function (col) {
            cols[col.getAttribute('data-col')] = col;
        });
        var resizing = null;

        function applyWidths(widths) {
            if (!widths) return;
            var any = false;
            COLUMNS.forEach(function (c) {
                var w = widths[c.key];
                // Ignore legacy pixel widths (values above 60 cannot be sane percentages).
                if (w && w <= 60 && cols[c.key]) { cols[c.key].style.width = w + '%'; any = true; }
            });
            if (any) host.querySelector('table').style.tableLayout = 'fixed';
        }

        function persistWidths() {
            try {
                var widths = {};
                COLUMNS.forEach(function (c) {
                    var col = cols[c.key];
                    if (col && col.style.width) widths[c.key] = parseFloat(col.style.width);
                });
                root.localStorage.setItem(STORAGE_KEY, JSON.stringify(widths));
            } catch (e) { /* storage unavailable */ }
        }

        function onResizeMove(e) {
            if (!resizing) return;
            // RTL layout: dragging the handle towards the left widens the column.
            var tableW = resizing.col.parentElement.getBoundingClientRect().width;
            var dxPct = (resizing.startX - e.clientX) / tableW * 100;
            var w = Math.max(3, resizing.startW + dxPct);
            resizing.col.style.width = w.toFixed(2) + '%';
        }

        function endResize() {
            document.removeEventListener('mousemove', onResizeMove);
            document.removeEventListener('mouseup', endResize);
            document.body.classList.remove('is-col-resizing');
            resizing = null;
            persistWidths();
        }

        function beginResize(e, key) {
            e.preventDefault();
            e.stopPropagation();
            var col = cols[key];
            if (!col) return;
            var table = host.querySelector('table');
            if (table.style.tableLayout !== 'fixed') {
                // Freeze the currently rendered widths so other columns keep their size.
                table.style.tableLayout = 'fixed';
                var tableW = table.getBoundingClientRect().width;
                COLUMNS.forEach(function (c) {
                    var th = host.querySelector('th[data-col="' + c.key + '"]');
                    if (cols[c.key] && th) {
                        cols[c.key].style.width = (th.getBoundingClientRect().width / tableW * 100).toFixed(2) + '%';
                    }
                });
            }
            resizing = { key: key, startX: e.clientX, startW: parseFloat(col.style.width), col: col };
            document.addEventListener('mousemove', onResizeMove);
            document.addEventListener('mouseup', endResize);
            document.body.classList.add('is-col-resizing');
        }

        host.querySelectorAll('.dg-resizer').forEach(function (handle) {
            handle.addEventListener('mousedown', function (e) {
                beginResize(e, handle.getAttribute('data-resize'));
            });
        });

        try {
            applyWidths(JSON.parse(root.localStorage.getItem(STORAGE_KEY) || 'null'));
        } catch (e) { /* storage unavailable */ }

        var rowTotalEls = {
            debit: host.querySelector('tfoot [data-rowtotal="debit"]'),
            credit: host.querySelector('tfoot [data-rowtotal="credit"]')
        };

        var ensuringBlank = false;

        /**
         * Rahkaran-style grid: always leave one blank trailing row. As soon as the
         * user picks an account or enters an amount on it, another blank row
         * appears underneath, so there is never a dead end at the bottom.
         *
         * "Used" means the row has an account or an amount — data the user
         * actually entered. Never key it off the description, or any other value
         * this function seeds into the new row: a self-fulfilling check here
         * loops forever (emit → reconcile → addLine → emit …) and freezes the tab.
         * The row it adds is deliberately empty for the same reason.
         */
        function ensureTrailingBlankRow() {
            // reconcile() runs on every store emit, and addLine() emits. Guard
            // against re-entry so a future mistake here can only ever cost one
            // extra row, never hang the page.
            if (ensuringBlank) return;
            ensuringBlank = true;
            try {
                var state = store.getState();
                var last = state.lines[state.lines.length - 1];
                var used = last && (last.subsidiaryAccountId || last.accountCode ||
                    Utils.parseAmount(last.debit) || Utils.parseAmount(last.credit));
                if (!used) return;
                // Truly empty: this row was not requested by the user, so it must not
                // carry the document description — otherwise every saved voucher shows
                // a phantom third article that repeats the header text.
                store.addLine(null, null, true);
            } finally {
                ensuringBlank = false;
            }
        }

        function cellClass(col, line) {
            var cls = 'dg-cell ' + col.cls;
            if (col.key === 'debit' || col.key === 'credit') cls += ' dg-num';
            return cls;
        }

        function buildRow(line) {
            var tr = document.createElement('tr');
            tr.className = 'dg-row';
            tr.setAttribute('data-id', line.id);
            tr.setAttribute('role', 'row');

            var cells = {};
            COLUMNS.forEach(function (col) {
                var td = document.createElement('td');
                td.className = cellClass(col, line);
                td.setAttribute('data-col', col.key);

                if (col.key === 'index') {
                    td.innerHTML = '<span class="dg-index"></span>';
                } else if (col.key === 'select') {
                    td.innerHTML = '<input type="checkbox" class="dg-select" aria-label="انتخاب سطر" tabindex="-1">';
                    td.querySelector('.dg-select').addEventListener('click', function (e) {
                        // Selection is handled by the row mousedown; keep the box in sync only.
                        e.stopPropagation();
                        store.selectLine(line.id, e.shiftKey || e.ctrlKey || e.metaKey);
                        onHierarchyChange(line.id);
                    });
                } else if (col.key === 'account') {
                    td.classList.add('dg-account-cell');
                    var pickerHost = document.createElement('div');
                    pickerHost.className = 'dg-picker-host';
                    td.appendChild(pickerHost);
                    var picker = onCreatePicker(pickerHost, {
                        onSelect: function (account) {
                            var prev = store.getLine(line.id);
                            var changed = !prev || prev.subsidiaryAccountId !== account.id;
                            store.updateLine(line.id, {
                                subsidiaryAccountId: account.id,
                                accountCode: account.code,
                                accountName: account.name,
                                groupCode: account.groupCode,
                                groupName: account.groupName,
                                generalCode: account.generalCode,
                                generalName: account.generalName,
                                // Changing the subsidiary invalidates the floating detail.
                                floatingDetailAccountId: changed ? null : (prev ? prev.floatingDetailAccountId : null),
                                floatingCode: changed ? '' : (prev ? prev.floatingCode : ''),
                                floatingName: changed ? '' : (prev ? prev.floatingName : ''),
                                level5: changed ? '' : (prev ? prev.level5 : '')
                            });
                            ensureTrailingBlankRow();
                            onHierarchyChange(line.id);
                            focusCell(line.id, 'debit');
                        },
                        onClear: function () {
                            store.updateLine(line.id, {
                                subsidiaryAccountId: null,
                                accountCode: '',
                                accountName: '',
                                groupCode: '',
                                groupName: '',
                                generalCode: '',
                                generalName: '',
                                floatingDetailAccountId: null,
                                floatingCode: '',
                                floatingName: '',
                                level5: ''
                            });
                            onHierarchyChange(line.id);
                        }
                    });
                    pickers[line.id] = picker;
                } else if (col.key === 'level5') {
                    td.classList.add('dg-detail-cell');
                    var detailHost = document.createElement('div');
                    detailHost.className = 'dg-picker-host';
                    td.appendChild(detailHost);
                    var detailPicker = onCreatePicker(detailHost, {
                        placeholder: 'تفصیلی…',
                        emptyText: 'تفصیلی‌ای برای این معین ثبت نشده',
                        dependsOnAccount: true,
                        isBlocked: function () {
                            var current = store.getLine(line.id);
                            return !(current && current.subsidiaryAccountId);
                        },
                        searchFn: function (q) {
                            var current = store.getLine(line.id);
                            var subId = current && current.subsidiaryAccountId;
                            if (!subId) return Promise.resolve([]);
                            return Service.searchFloatingDetails(subId, q);
                        },
                        onSelect: function (item) {
                            store.updateLine(line.id, {
                                floatingDetailAccountId: item.id,
                                floatingCode: item.code,
                                floatingName: item.name,
                                level5: item.code + ' - ' + item.name
                            });
                            onHierarchyChange(line.id);
                            focusCell(line.id, 'debit');
                        },
                        onClear: function () {
                            store.updateLine(line.id, {
                                floatingDetailAccountId: null,
                                floatingCode: '',
                                floatingName: '',
                                level5: ''
                            });
                            onHierarchyChange(line.id);
                        }
                    });
                    detailPickers[line.id] = detailPicker;
                } else if (col.key === 'debit' || col.key === 'credit') {
                    var inp = document.createElement('input');
                    inp.type = 'text';
                    inp.inputMode = 'numeric';
                    inp.className = 'dg-input dg-amount';
                    inp.setAttribute('aria-label', col.label);
                    inp.setAttribute('dir', 'ltr');
                    inp.placeholder = '0';
                    inp.addEventListener('input', function () {
                        var caretFromEnd = inp.value.length - (inp.selectionStart || 0);
                        var formatted = Utils.formatAmount(inp.value);
                        inp.value = formatted;
                        var pos = Math.max(0, formatted.length - caretFromEnd);
                        try { inp.setSelectionRange(pos, pos); } catch (e) { /* ignore */ }
                        var patch = {};
                        patch[col.key] = formatted;
                        store.updateLine(line.id, patch);
                        ensureTrailingBlankRow();
                    });
                    inp.addEventListener('keydown', function (e) {
                        handleCellKeydown(e, line.id, col.key, inp);
                    });
                    inp.addEventListener('focus', function () {
                        store.setActiveLine(line.id);
                    });
                    td.appendChild(inp);
                } else {
                    var text = document.createElement('input');
                    text.type = 'text';
                    text.className = 'dg-input';
                    text.setAttribute('aria-label', col.label);
                    text.addEventListener('input', function () {
                        var patch = {};
                        patch[col.key] = text.value;
                        store.updateLine(line.id, patch);
                    });
                    text.addEventListener('keydown', function (e) {
                        handleCellKeydown(e, line.id, col.key, text);
                    });
                    text.addEventListener('focus', function () {
                        store.setActiveLine(line.id);
                    });
                    td.appendChild(text);
                }

                td.addEventListener('mousedown', function (e) {
                    if (e.target.classList.contains('dg-select') || e.target.closest('.acc-picker')) return;
                    handleRowMouseDown(e, line.id);
                });

                tr.appendChild(td);
                cells[col.key] = td;
            });

            return { tr: tr, cells: cells };
        }

        function handleRowMouseDown(e, lineId) {
            var state = store.getState();
            if (e.shiftKey && lastClickedId) {
                store.selectRange(lastClickedId, lineId);
            } else if (e.ctrlKey || e.metaKey) {
                store.selectLine(lineId, true);
                lastClickedId = lineId;
            } else {
                store.selectLine(lineId, false);
                lastClickedId = lineId;
            }
            onHierarchyChange(lineId);
        }

        function handleCellKeydown(e, lineId, colKey, input) {
            var state = store.getState();
            var idx = state.lines.findIndex(function (l) { return l.id === lineId; });
            var colIdx = COLUMNS.findIndex(function (c) { return c.key === colKey; });

            if (e.key === 'Enter') {
                e.preventDefault();
                if (idx === state.lines.length - 1 && colIdx >= COLUMNS.length - 2) {
                    var newLine = store.addLine(lineId, { description: state.document.description || '' });
                    focusCell(newLine.id, 'account');
                } else {
                    var nextCol = COLUMNS[colIdx + 1];
                    if (nextCol && nextCol.editable) focusCell(lineId, nextCol.key);
                    else if (state.lines[idx + 1]) focusCell(state.lines[idx + 1].id, 'account');
                    else {
                        var added = store.addLine(lineId, { description: state.document.description || '' });
                        focusCell(added.id, 'account');
                    }
                }
                return;
            }

            if (e.key === 'Tab') {
                // Let the browser move focus; the natural DOM order is correct.
                return;
            }

            if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
                var dir = e.key === 'ArrowDown' ? 1 : -1;
                var target = state.lines[idx + dir];
                if (target) {
                    e.preventDefault();
                    focusCell(target.id, colKey);
                }
                return;
            }

            if (e.key === 'Insert') {
                e.preventDefault();
                var inserted = store.addLine(lineId, { description: state.document.description || '' });
                focusCell(inserted.id, 'account');
                return;
            }

            if (e.key === 'Delete' && (e.ctrlKey || e.metaKey)) {
                e.preventDefault();
                store.removeLines(state.selectedIds.length ? state.selectedIds : [lineId]);
                return;
            }

            if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'd') {
                e.preventDefault();
                var dup = store.duplicateLine(lineId);
                if (dup) focusCell(dup.id, 'account');
                return;
            }
        }

        function focusCell(lineId, colKey) {
            var entry = rowMap[lineId];
            if (!entry) return;
            if (colKey === 'select') { store.setActiveLine(lineId); return; }
            var td = entry.cells[colKey];
            if (!td) return;
            var input = td.querySelector('input');
            if (input) {
                input.focus();
                if (input.select) { try { input.select(); } catch (e) { /* ignore */ } }
            } else if (colKey === 'account' && pickers[lineId]) {
                pickers[lineId].focus();
            } else if (colKey === 'level5' && detailPickers[lineId]) {
                detailPickers[lineId].focus();
            }
            store.setActiveLine(lineId);
        }

        function syncRow(line, index) {
            var entry = rowMap[line.id];
            if (!entry) {
                entry = buildRow(line);
                rowMap[line.id] = entry;
                tbody.appendChild(entry.tr);
            }

            var tr = entry.tr;
            var state = store.getState();
            var isSelected = state.selectedIds.indexOf(line.id) >= 0;
            tr.classList.toggle('is-selected', isSelected);
            tr.classList.toggle('is-active', state.activeLineId === line.id);
            tr.classList.toggle('has-error', !!state.lineErrors[line.id]);

            var indexEl = entry.cells.index.querySelector('.dg-index');
            if (indexEl) indexEl.textContent = Utils.toPersianDigits(index + 1);

            var selectBox = entry.cells.select.querySelector('.dg-select');
            if (selectBox) selectBox.checked = isSelected;

            // Account picker value (only when it differs to avoid caret jumps)
            var picker = pickers[line.id];
            if (picker) {
                var current = picker.getValue();
                var currentCode = current ? current.code : '';
                if ((line.accountCode || '') !== (currentCode || '')) {
                    picker.setValue(line.accountCode ? { code: line.accountCode, name: line.accountName } : null);
                }
            }

            var detailPicker = detailPickers[line.id];
            if (detailPicker) {
                var dCurrent = detailPicker.getValue();
                var dCode = dCurrent ? dCurrent.code : '';
                if ((line.floatingCode || '') !== (dCode || '')) {
                    detailPicker.setValue(line.floatingCode ? { code: line.floatingCode, name: line.floatingName } : null);
                }
            }

            ['level6', 'level7', 'description'].forEach(function (key) {
                var input = entry.cells[key].querySelector('input');
                if (input && document.activeElement !== input) input.value = line[key] || '';
            });

            // Debit and credit are mutually exclusive: reflect the cleared side.
            var dInput = entry.cells.debit.querySelector('input');
            var cInput = entry.cells.credit.querySelector('input');
            if (dInput && document.activeElement !== dInput) dInput.value = line.debit || '';
            if (cInput && document.activeElement !== cInput) cInput.value = line.credit || '';

            var debitInput = entry.cells.debit.querySelector('input');
            var creditInput = entry.cells.credit.querySelector('input');
            if (debitInput) debitInput.classList.toggle('has-value', !!Utils.parseAmount(line.debit));
            if (creditInput) creditInput.classList.toggle('has-value', !!Utils.parseAmount(line.credit));

            // The floating-detail picker is meaningless without a subsidiary account.
            var dPicker = detailPickers[line.id];
            var dInput = dPicker && dPicker.inputEl ? dPicker.inputEl() : null;
            var hasAccount = !!line.subsidiaryAccountId;
            entry.cells.level5.classList.toggle('is-blocked', !hasAccount);
            if (dInput) {
                dInput.readOnly = !hasAccount;
                dInput.placeholder = hasAccount ? 'تفصیلی…' : '—';
                dInput.title = hasAccount ? '' : 'ابتدا کد معین را انتخاب کنید';
                dInput.tabIndex = hasAccount ? 0 : -1;
            }
        }

        function renderRowTotals() {
            var totals = Utils.computeTotals(store.getState().lines);
            if (rowTotalEls.debit) rowTotalEls.debit.textContent = totals.debit ? Utils.formatAmount(totals.debit) : '';
            if (rowTotalEls.credit) rowTotalEls.credit.textContent = totals.credit ? Utils.formatAmount(totals.credit) : '';
        }

        // ── Filler rows ─────────────────────────────────────────────
        // The grid box is taller than the real lines. Rather than leave a white
        // gap above the "جمع" footer, pad the body with inert blank rows (like a
        // desktop data-entry grid). They are purely visual: never in the store,
        // never selectable, never part of the saved payload.
        var fillers = [];

        function buildFiller() {
            var tr = document.createElement('tr');
            tr.className = 'dg-row dg-filler';
            tr.setAttribute('aria-hidden', 'true');
            COLUMNS.forEach(function (col) {
                var td = document.createElement('td');
                td.className = 'dg-cell ' + col.cls;
                tr.appendChild(td);
            });
            return tr;
        }

        function syncFillers() {
            var ROW_H = 24;
            var available = scrollEl.clientHeight;
            if (!available) return;
            // Sticky header eats into the scroll area; footer sits below the body.
            var thead = scrollEl.querySelector('thead');
            var tfoot = scrollEl.querySelector('tfoot');
            var chrome = (thead ? thead.getBoundingClientRect().height : 0) +
                (tfoot ? tfoot.getBoundingClientRect().height : 0);
            var bodySpace = Math.max(0, available - chrome);
            var wanted = Math.floor(bodySpace / ROW_H) - store.getState().lines.length;
            if (wanted < 0) wanted = 0;
            if (wanted > 400) wanted = 400;

            while (fillers.length < wanted) {
                var tr = buildFiller();
                fillers.push(tr);
                tbody.appendChild(tr);
            }
            while (fillers.length > wanted) {
                fillers.pop().remove();
            }
        }

        /** Real rows first (in state order), then the inert filler rows. */
        function placeRows() {
            var state = store.getState();
            state.lines.forEach(function (line, index) {
                var entry = rowMap[line.id];
                if (!entry) return;
                if (tbody.children[index] !== entry.tr) {
                    tbody.insertBefore(entry.tr, tbody.children[index] || null);
                }
            });
            fillers.forEach(function (tr) {
                tbody.appendChild(tr);
            });
        }

        root.addEventListener('resize', function () { syncFillers(); placeRows(); });

        var lastSignature = '';

        function reconcile() {
            renderRowTotals();
            syncFillers();

            var state = store.getState();
            // Skip work when nothing the grid renders has changed (e.g. header typing).
            var signature = state.lines.map(function (l) {
                return [l.id, l.accountCode, l.level5, l.level6, l.level7, l.description, l.debit, l.credit].join('\u0001');
            }).join('\u0002') + '|' + state.selectedIds.join(',') + '|' + state.activeLineId + '|' +
                Object.keys(state.lineErrors).join(',');
            if (signature === lastSignature) { syncFillers(); placeRows(); return; }
            lastSignature = signature;

            var seen = {};

            state.lines.forEach(function (line, index) {
                seen[line.id] = true;
                syncRow(line, index);
            });

            Object.keys(rowMap).forEach(function (id) {
                if (!seen[id]) {
                    rowMap[id].tr.remove();
                    if (pickers[id]) { pickers[id].destroy(); delete pickers[id]; }
                    if (detailPickers[id]) { detailPickers[id].destroy(); delete detailPickers[id]; }
                    delete rowMap[id];
                }
            });

            placeRows();
            // A document opened for edit ends on its last saved line; keep a blank
            // entry row underneath it, same as a freshly started voucher.
            ensureTrailingBlankRow();
        }

        // ── Public toolbar actions ──────────────────────────────────
        function selectedIds() {
            var state = store.getState();
            return state.selectedIds.length ? state.selectedIds.slice() : (state.activeLineId ? [state.activeLineId] : []);
        }

        function addRow() {
            var state = store.getState();
            var anchor = state.activeLineId || (state.lines[state.lines.length - 1] || {}).id;
            var line = store.addLine(anchor, { description: state.document.description || '' });
            focusCell(line.id, 'account');
            if (scrollEl) scrollEl.scrollTop = scrollEl.scrollHeight;
            return line;
        }

        function deleteRows() {
            store.removeLines(selectedIds());
        }

        function move(dir) {
            var ids = selectedIds();
            if (ids.length !== 1) return;
            store.moveLine(ids[0], dir);
            focusCell(ids[0], 'account');
        }

        function copy(cut) {
            return store.copySelection(cut);
        }

        function paste() {
            return store.pasteLines();
        }

        function duplicate() {
            var ids = selectedIds();
            if (ids.length !== 1) return null;
            var dup = store.duplicateLine(ids[0]);
            if (dup) focusCell(dup.id, 'account');
            return dup;
        }

        function focusFirst() {
            var state = store.getState();
            if (state.lines.length) focusCell(state.lines[0].id, 'account');
        }

        var unsubscribe = store.subscribe(reconcile);
        ensureTrailingBlankRow();
        reconcile();

        return {
            addRow: addRow,
            deleteRows: deleteRows,
            moveUp: function () { move(-1); },
            moveDown: function () { move(1); },
            copy: function () { return copy(false); },
            cut: function () { return copy(true); },
            paste: paste,
            duplicate: duplicate,
            focusFirst: focusFirst,
            focusCell: focusCell,
            selectedIds: selectedIds,
            destroy: function () {
                unsubscribe();
                Object.keys(pickers).forEach(function (id) { pickers[id].destroy(); });
                Object.keys(detailPickers).forEach(function (id) { detailPickers[id].destroy(); });
                pickers = {};
                detailPickers = {};
                rowMap = {};
                host.innerHTML = '';
            }
        };
    }

    root.RhynoAccounting = root.RhynoAccounting || {};
    root.RhynoAccounting.createLinesGrid = createGrid;
})(typeof window !== 'undefined' ? window : globalThis);
