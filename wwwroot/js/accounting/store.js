/**
 * Rhyno ERP — Accounting document store.
 *
 * A tiny observable store that owns the document state (header + lines),
 * selection, clipboard and dirty tracking. UI components subscribe to it;
 * they never mutate the DOM-derived state directly.
 */
(function (root) {
    'use strict';

    var Utils = root.RhynoAccounting.Utils;

    function emptyLine() {
        return {
            id: Utils.uid('line'),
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
            level5: '',
            level6: '',
            level7: '',
            description: '',
            debit: '',
            credit: '',
            error: null
        };
    }

    function emptyDocument() {
        return {
            id: null,
            documentNo: null,
            dailyNo: null,
            voucherDate: '',
            issuer: '',
            journalTypeId: null,
            fiscalYearId: null,
            referenceNo: '',
            description: '',
            status: '',
            statusText: '',
            postingStatus: '',
            isReversed: false,
            isEditable: true,
            lastModifiedBy: ''
        };
    }

    function createStore() {
        var initialLines = [emptyLine(), emptyLine()];
        var state = {
            document: emptyDocument(),
            lines: initialLines,
            // First row is selected by default so copy/cut/duplicate work
            // without requiring an explicit row click first.
            selectedIds: [initialLines[0].id],
            activeLineId: initialLines[0].id,
            clipboard: null,
            dirty: false,
            saving: false,
            headerErrors: {},
            lineErrors: {},
            journalTypes: [],
            fiscalYears: []
        };

        var listeners = [];

        function emit() {
            var snapshot = state;
            listeners.forEach(function (fn) {
                try { fn(snapshot); } catch (e) { /* isolate listener failures */ }
            });
        }

        function subscribe(fn) {
            listeners.push(fn);
            return function () {
                listeners = listeners.filter(function (l) { return l !== fn; });
            };
        }

        function touch() {
            state.dirty = true;
            emit();
        }

        // ── Document ────────────────────────────────────────────────
        function loadDocument(doc, lines) {
            state.document = Object.assign(emptyDocument(), doc || {});
            state.lines = (lines && lines.length ? lines : [emptyLine(), emptyLine()]).map(function (l) {
                return Object.assign(emptyLine(), l);
            });
            state.selectedIds = state.lines.length ? [state.lines[0].id] : [];
            state.activeLineId = state.selectedIds[0] || null;
            state.dirty = false;
            state.headerErrors = {};
            state.lineErrors = {};
            emit();
        }

        function setHeaderField(field, value, silent) {
            if (state.document[field] === value) return;
            state.document[field] = value;
            if (state.headerErrors[field]) delete state.headerErrors[field];
            if (silent) emit();
            else touch();
        }

        function setJournalTypes(list) {
            state.journalTypes = list || [];
            emit();
        }

        function setFiscalYears(list) {
            state.fiscalYears = list || [];
            emit();
        }

        // ── Lines ───────────────────────────────────────────────────
        function getLine(id) {
            return state.lines.filter(function (l) { return l.id === id; })[0] || null;
        }

        /** silent=true appends a row without moving selection or flagging the document dirty. */
        function addLine(afterId, overrides, silent) {
            var line = Object.assign(emptyLine(), overrides || {});
            if (afterId) {
                var idx = state.lines.findIndex(function (l) { return l.id === afterId; });
                state.lines.splice(idx + 1, 0, line);
            } else {
                state.lines.push(line);
            }
            if (silent) {
                emit();
            } else {
                state.selectedIds = [line.id];
                state.activeLineId = line.id;
                touch();
            }
            return line;
        }

        function updateLine(id, patch) {
            var line = getLine(id);
            if (!line) return;
            Object.assign(line, patch);
            if (patch.debit !== undefined && Utils.parseAmount(patch.debit) > 0) line.credit = '';
            if (patch.credit !== undefined && Utils.parseAmount(patch.credit) > 0) line.debit = '';
            if (line.error) line.error = null;
            if (state.lineErrors[id]) delete state.lineErrors[id];
            touch();
        }

        function removeLines(ids) {
            var set = {};
            (ids || []).forEach(function (id) { set[id] = true; });
            var remaining = state.lines.filter(function (l) { return !set[l.id]; });
            if (!remaining.length) remaining = [emptyLine()];
            state.lines = remaining;
            state.selectedIds = state.selectedIds.filter(function (id) { return !set[id]; });
            if (!state.selectedIds.length) state.selectedIds = [state.lines[0].id];
            state.activeLineId = state.selectedIds[0];
            touch();
        }

        function moveLine(id, direction) {
            var idx = state.lines.findIndex(function (l) { return l.id === id; });
            var target = idx + direction;
            if (idx < 0 || target < 0 || target >= state.lines.length) return;
            var tmp = state.lines[idx];
            state.lines[idx] = state.lines[target];
            state.lines[target] = tmp;
            touch();
        }

        function duplicateLine(id) {
            var line = getLine(id);
            if (!line) return null;
            var copy = Object.assign({}, line, { id: Utils.uid('line') });
            return addLine(id, copy);
        }

        function selectLine(id, additive) {
            if (additive) {
                var exists = state.selectedIds.indexOf(id) >= 0;
                state.selectedIds = exists
                    ? state.selectedIds.filter(function (x) { return x !== id; })
                    : state.selectedIds.concat([id]);
            } else {
                state.selectedIds = [id];
            }
            state.activeLineId = id;
            emit();
        }

        function selectRange(fromId, toId) {
            var a = state.lines.findIndex(function (l) { return l.id === fromId; });
            var b = state.lines.findIndex(function (l) { return l.id === toId; });
            if (a < 0 || b < 0) return;
            var lo = Math.min(a, b);
            var hi = Math.max(a, b);
            state.selectedIds = state.lines.slice(lo, hi + 1).map(function (l) { return l.id; });
            state.activeLineId = toId;
            emit();
        }

        function setActiveLine(id) {
            state.activeLineId = id;
            emit();
        }

        // ── Clipboard ───────────────────────────────────────────────
        function copySelection(cut) {
            var set = {};
            state.selectedIds.forEach(function (id) { set[id] = true; });
            var picked = state.lines.filter(function (l) { return set[l.id]; });
            if (!picked.length) return false;
            state.clipboard = {
                cut: !!cut,
                lines: picked.map(function (l) {
                    var clone = Object.assign({}, l);
                    clone.id = null;
                    return clone;
                })
            };
            if (cut) removeLines(state.selectedIds);
            else emit();
            return true;
        }

        function pasteLines() {
            if (!state.clipboard || !state.clipboard.lines.length) return false;
            var anchorId = state.activeLineId;
            var inserted = [];
            state.clipboard.lines.forEach(function (l) {
                var line = Object.assign(emptyLine(), l);
                inserted.push(line);
            });
            var idx = anchorId
                ? state.lines.findIndex(function (x) { return x.id === anchorId; }) + 1
                : state.lines.length;
            state.lines.splice.apply(state.lines, [idx, 0].concat(inserted));
            state.selectedIds = inserted.map(function (l) { return l.id; });
            state.activeLineId = inserted.length ? inserted[0].id : anchorId;
            if (state.clipboard.cut) state.clipboard = null;
            touch();
            return true;
        }

        // ── Validation ──────────────────────────────────────────────
        function validate() {
            var result = Utils.validateDocument(state.document, state.lines);
            state.headerErrors = result.headerErrors;
            state.lineErrors = result.lineErrors;
            emit();
            return result;
        }

        function setSaving(flag) {
            state.saving = !!flag;
            emit();
        }

        function markClean() {
            state.dirty = false;
            emit();
        }

        function reset() {
            state.document = emptyDocument();
            state.lines = [emptyLine(), emptyLine()];
            state.selectedIds = [state.lines[0].id];
            state.activeLineId = state.lines[0].id;
            state.dirty = false;
            state.headerErrors = {};
            state.lineErrors = {};
            emit();
        }

        function getState() { return state; }

        return {
            subscribe: subscribe,
            getState: getState,
            loadDocument: loadDocument,
            setHeaderField: setHeaderField,
            setJournalTypes: setJournalTypes,
            setFiscalYears: setFiscalYears,
            getLine: getLine,
            addLine: addLine,
            updateLine: updateLine,
            removeLines: removeLines,
            moveLine: moveLine,
            duplicateLine: duplicateLine,
            selectLine: selectLine,
            selectRange: selectRange,
            setActiveLine: setActiveLine,
            copySelection: copySelection,
            pasteLines: pasteLines,
            validate: validate,
            setSaving: setSaving,
            markClean: markClean,
            reset: reset,
            emptyLine: emptyLine
        };
    }

    root.RhynoAccounting = root.RhynoAccounting || {};
    root.RhynoAccounting.createStore = createStore;
})(typeof window !== 'undefined' ? window : globalThis);
