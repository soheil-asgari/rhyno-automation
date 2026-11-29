(function () {
    'use strict';

    const params = new URLSearchParams(window.location.search);
    const fmt = (v) => new Intl.NumberFormat('fa-IR').format(v || 0);
    const faNum = (n) => String(n).replace(/\d/g, d => '۰۱۲۳۴۵۶۷۸۹'[d]);

    function buildQuery() {
        const qs = new URLSearchParams();
        for (const key of ['level', 'code', 'fromFiscalYear', 'toFiscalYear', 'voucherTypes']) {
            const v = params.get(key);
            if (v) qs.set(key, v);
        }
        return qs.toString();
    }

    function esc(v) {
        const d = document.createElement('div');
        d.textContent = v == null ? '' : String(v);
        return d.innerHTML;
    }

    let rows = [];

    function numCell(value, cls) {
        const v = value || 0;
        const zeroCls = v === 0 ? ' tx-zero' : '';
        return `<td class="tx-num ${cls}${zeroCls}">${fmt(v)}</td>`;
    }

    function render(filterText) {
        const tbody = document.getElementById('txBody');
        const f = (filterText || '').trim();
        const visible = f
            ? rows.filter(r => (r.description || '').includes(f) || (r.voucherNumber || '').includes(f))
            : rows;

        if (!visible.length) {
            tbody.innerHTML = `<tr class="tx-empty"><td colspan="10">موردی یافت نشد.</td></tr>`;
            updateTotals(rows);
            return;
        }

        let totalDebit = 0, totalCredit = 0, running = 0;
        const frag = document.createDocumentFragment();

        visible.forEach((tx, i) => {
            const debit = tx.debit || 0, credit = tx.credit || 0;
            totalDebit += debit;
            totalCredit += credit;
            running += debit - credit;

            const tr = document.createElement('tr');
            tr.innerHTML = `
                <td class="tx-col-check"><input type="checkbox" class="tx-row-check" /></td>
                <td>${faNum(i + 1)}</td>
                <td><span class="tx-voucher-no">${esc(tx.voucherNumber) || '—'}</span></td>
                <td class="tx-date">${esc(tx.voucherDate)}</td>
                <td><span class="tx-journal">${esc(tx.journalType) || '—'}</span></td>
                <td class="tx-desc">${esc(tx.description)}</td>
                ${numCell(debit, 'tx-num-debit')}
                ${numCell(credit, 'tx-num-credit')}
                ${numCell(running, 'tx-num-balance')}
                <td><span class="tx-src">${esc(tx.sourceModule) || '—'}</span></td>`;
            tr.addEventListener('click', (e) => {
                if (e.target.closest('input[type="checkbox"]')) return;
                window.open(`/Finance/Vouchers/Edit/${tx.voucherHeaderId}`, '_blank');
            });
            frag.appendChild(tr);
        });

        tbody.innerHTML = '';
        tbody.appendChild(frag);
        updateTotals(rows);
    }

    function updateTotals(all) {
        let d = 0, c = 0;
        all.forEach(r => { d += r.debit || 0; c += r.credit || 0; });
        const set = (id, v) => { const el = document.getElementById(id); if (el) el.value = fmt(v); };
        set('fDebit', d);
        set('fCredit', c);
        set('fBalance', d - c);
        const pg = document.getElementById('pgCount');
        if (pg) pg.textContent = faNum(Math.max(1, Math.ceil(all.length / 50)));
    }

    async function load() {
        const tbody = document.getElementById('txBody');
        try {
            const res = await fetch(`/AccountReview/Transactions?${buildQuery()}`, {
                headers: { 'Accept': 'application/json' }
            });
            if (!res.ok) throw new Error('HTTP ' + res.status);
            const data = await res.json();
            rows = data || [];
            render('');
        } catch (err) {
            console.error('Error loading transactions:', err);
            tbody.innerHTML = '<tr class="tx-error"><td colspan="10"><i class="bi bi-exclamation-triangle"></i> خطا در بارگذاری داده‌ها. لطفاً مجدد تلاش کنید.</td></tr>';
        }
    }

    document.getElementById('fltDesc')?.addEventListener('input', (e) => render(e.target.value));

    const doPrint = () => window.print();
    document.getElementById('btnPrint')?.addEventListener('click', doPrint);
    document.getElementById('btnPrint2')?.addEventListener('click', doPrint);
    document.getElementById('btnBack')?.addEventListener('click', () => window.close());

    document.getElementById('btnExcel')?.addEventListener('click', () => {
        if (!rows.length) return;
        const header = ['ردیف', 'شماره سند', 'تاریخ', 'نوع سند', 'شرح', 'بدهکار', 'بستانکار', 'مانده'];
        const lines = [header.join(',')];
        let running = 0;
        rows.forEach((tx, i) => {
            running += (tx.debit || 0) - (tx.credit || 0);
            const cells = [i + 1, tx.voucherNumber || '', tx.voucherDate || '', tx.journalType || '',
                `"${(tx.description || '').replace(/"/g, '""')}"`, tx.debit || 0, tx.credit || 0, running];
            lines.push(cells.join(','));
        });
        const blob = new Blob(['\uFEFF' + lines.join('\n')], { type: 'text/csv;charset=utf-8' });
        const a = document.createElement('a');
        a.href = URL.createObjectURL(blob);
        a.download = 'account-transactions.csv';
        a.click();
        URL.revokeObjectURL(a.href);
    });

    load();
})();
