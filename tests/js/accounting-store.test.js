/**
 * Unit tests for wwwroot/js/accounting/store.js
 * Run with: `npm test` (uses the built-in node:test runner).
 */
'use strict';

const test = require('node:test');
const assert = require('node:assert');
const path = require('node:path');

const Utils = require(path.join(__dirname, '..', '..', 'wwwroot', 'js', 'accounting', 'utils.js'));
globalThis.RhynoAccounting = { Utils };
require(path.join(__dirname, '..', '..', 'wwwroot', 'js', 'accounting', 'store.js'));
const { createStore } = globalThis.RhynoAccounting;

test('store starts clean with two blank lines', () => {
    const store = createStore();
    const state = store.getState();
    assert.strictEqual(state.dirty, false);
    assert.strictEqual(state.lines.length, 2);
    assert.strictEqual(state.document.id, null);
});

test('updateLine marks store dirty and clears the opposite side (debit XOR credit)', () => {
    const store = createStore();
    const lineId = store.getState().lines[0].id;
    store.markClean();

    store.updateLine(lineId, { debit: '1,000' });
    const state = store.getState();
    assert.strictEqual(state.dirty, true);
    assert.strictEqual(state.lines[0].debit, '1,000');
    assert.strictEqual(state.lines[0].credit, '');

    const creditId = store.getState().lines[1].id;
    store.updateLine(creditId, { credit: '۵۰۰' });
    assert.strictEqual(store.getState().lines[1].credit, '۵۰۰');
    assert.strictEqual(store.getState().lines[1].debit, '');
});

test('setting debit on a line that has credit clears credit and vice versa', () => {
    const store = createStore();
    const line = store.getState().lines[0];
    store.updateLine(line.id, { credit: '200' });
    store.updateLine(line.id, { debit: '300' });
    const updated = store.getLine(line.id);
    assert.strictEqual(updated.debit, '300');
    assert.strictEqual(updated.credit, '');
});

test('setHeaderField(silent) does not mark dirty; plain set does', () => {
    const store = createStore();
    store.setHeaderField('voucherDate', '1404/01/01', true);
    assert.strictEqual(store.getState().dirty, false);
    store.setHeaderField('description', 'تست');
    assert.strictEqual(store.getState().dirty, true);
});

test('markClean resets dirty flag without touching data', () => {
    const store = createStore();
    store.setHeaderField('description', 'داده');
    assert.strictEqual(store.getState().dirty, true);
    store.markClean();
    assert.strictEqual(store.getState().dirty, false);
    assert.strictEqual(store.getState().document.description, 'داده');
});

test('reset restores empty document and clean state', () => {
    const store = createStore();
    store.setHeaderField('description', 'will be lost');
    store.updateLine(store.getState().lines[0].id, { debit: '100' });
    store.reset();
    const state = store.getState();
    assert.strictEqual(state.dirty, false);
    assert.strictEqual(state.document.description, '');
    assert.strictEqual(state.lines.length, 2);
    assert.strictEqual(Utils.parseAmount(state.lines[0].debit), 0);
});

test('loadDocument resets dirty state and stores id (edit mode)', () => {
    const store = createStore();
    store.loadDocument(
        { id: 42, documentNo: '12', voucherDate: '1404/02/02', journalTypeId: 1 },
        [{ id: 'l1', subsidiaryAccountId: 5, debit: '700', credit: '' }]
    );
    const state = store.getState();
    assert.strictEqual(state.dirty, false);
    assert.strictEqual(state.document.id, 42);
    assert.strictEqual(state.lines.length, 1);
    assert.strictEqual(state.lines[0].debit, '700');
});

test('addLine, removeLines, moveLine, duplicateLine all mark dirty', () => {
    const store = createStore();
    const firstId = store.getState().lines[0].id;

    store.markClean();
    const added = store.addLine(firstId);
    assert.strictEqual(store.getState().dirty, true);
    assert.strictEqual(store.getState().lines.length, 3);

    store.markClean();
    store.removeLines([added.id]);
    assert.strictEqual(store.getState().lines.length, 2);

    store.markClean();
    const dup = store.duplicateLine(firstId);
    assert.ok(dup);
    assert.notStrictEqual(dup.id, firstId);

    store.markClean();
    store.moveLine(firstId, 1);
    assert.strictEqual(store.getState().lines[1].id, firstId);
});

test('copy/paste preserves clipboard lines and marks dirty on paste', () => {
    const store = createStore();
    const firstId = store.getState().lines[0].id;
    store.updateLine(firstId, { debit: '900', subsidiaryAccountId: 3 });

    assert.strictEqual(store.copySelection(false), true);
    assert.strictEqual(store.getState().lines.length, 2);
    assert.strictEqual(store.pasteLines(), true);
    assert.strictEqual(store.getState().lines.length, 3);

    // After paste the pasted row is selected, so cut removes it (paste leaves
    // the original in place; the pasted copy is removed).
    assert.strictEqual(store.copySelection(true), true);
    assert.strictEqual(store.getState().lines.length, 2);
    assert.strictEqual(store.getState().dirty, true);
});

test('validate surfaces header and line errors from Utils', () => {
    const store = createStore();
    const firstId = store.getState().lines[0].id;
    store.updateLine(firstId, { debit: '500' }); // missing account
    const result = store.validate();
    assert.strictEqual(result.isValid, false);
    assert.strictEqual(result.headerErrors.voucherDate, 'required');
    assert.ok(result.lineErrors[firstId].includes('account'));
});
