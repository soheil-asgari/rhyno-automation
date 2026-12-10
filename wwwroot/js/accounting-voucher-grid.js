var VoucherGrid = (function () {
    var state = {
        page: 1,
        pageSize: 50,
        totalCount: 0,
        filters: {},
        selectedId: null,
        selectedStatus: null,
        selectedVoucherNo: ''
    };

    function $(id) { return document.getElementById(id); }

    function init() {
        bindEvents();
        loadData();
    }

    function bindEvents() {
        var filterInputs = document.querySelectorAll('.rk-f-cell input');
        var timer = null;

        function applyFilter(input) {
            var key = input.getAttribute('data-filter');
            state.filters[key] = input.value.trim();
            state.page = 1;
            loadData();
        }

        filterInputs.forEach(function (input) {
            input.addEventListener('input', function (e) {
                clearTimeout(timer);
                timer = setTimeout(function () { applyFilter(e.target); }, 400);
            });
            input.addEventListener('keydown', function (e) {
                if (e.key === 'Enter') {
                    e.preventDefault();
                    clearTimeout(timer);
                    applyFilter(e.target);
                }
            });
        });

        $('btnClearFilters').addEventListener('click', function () {
            filterInputs.forEach(function (inp) { inp.value = ''; });
            state.filters = {};
            state.page = 1;
            loadData();
        });

        $('btnToggleFilter').addEventListener('click', function () {
            document.querySelector('.rk-filter-row').classList.toggle('rk-filter-hidden');
        });

        $('btnNextPage').addEventListener('click', function () {
            var maxPage = Math.ceil(state.totalCount / state.pageSize) || 1;
            if (state.page < maxPage) { state.page++; loadData(); }
        });

        $('btnPrevPage').addEventListener('click', function () {
            if (state.page > 1) { state.page--; loadData(); }
        });

        $('vPageSize').addEventListener('change', function (e) {
            state.pageSize = parseInt(e.target.value, 10) || 50;
            state.page = 1;
            loadData();
        });

        $('btnExportExcel').addEventListener('click', exportExcel);
        $('btnPrint').addEventListener('click', printList);

        // دکمه ذره‌بین بالای صفحه: نمایش/مخفی کردن سطر فیلتر
        $('btnHeaderSearch').addEventListener('click', function () {
            document.querySelector('.rk-filter-row').classList.toggle('rk-filter-hidden');
        });

        // برای ورودی‌های عددی، ارقام فارسی را به انگلیسی تبدیل کن
        ['voucherNo', 'dailyNo', 'amount', 'referenceNo'].forEach(function (key) {
            var inp = document.querySelector('.rk-f-cell input[data-filter="' + key + '"]');
            if (inp) {
                inp.addEventListener('blur', function () {
                    inp.value = toEnglishDigits(inp.value);
                });
            }
        });

        initMenus();
        initAttachments();

        document.querySelectorAll('.rk-f-arrow').forEach(function (arrow) {
            arrow.addEventListener('click', function () {
                arrow.parentNode.querySelector('input').focus();
            });
        });

        // جستجوی سریع سراسری (Rahkaran-style quick search)
        var quickSearch = document.createElement('div');
        quickSearch.className = 'rk-quick-search';
        quickSearch.innerHTML =
            '<input type="text" id="rkQuickSearch" placeholder="جستجوی سریع: شماره سند، شرح، صادرکننده… (Ctrl+F)" autocomplete="off" />' +
            '<button type="button" id="rkQuickSearchClear" title="پاک کردن">✕</button>';
        var toolbarContainer = document.querySelector('.rk-toolbar-container');
        if (toolbarContainer) toolbarContainer.parentNode.insertBefore(quickSearch, toolbarContainer);

        var qsInput = $('rkQuickSearch');
        var qsTimer = null;
        if (qsInput) {
            qsInput.addEventListener('input', function () {
                clearTimeout(qsTimer);
                var term = qsInput.value.trim();
                qsTimer = setTimeout(function () {
                    state.filters = {};
                    filterInputs.forEach(function (inp) { inp.value = ''; });
                    if (term) state.filters.quickSearch = term;
                    state.page = 1;
                    loadData();
                }, 350);
            });
        }
        var qsClear = $('rkQuickSearchClear');
        if (qsClear) {
            qsClear.addEventListener('click', function () {
                qsInput.value = '';
                delete state.filters.quickSearch;
                state.page = 1;
                loadData();
            });
        }

        // میان‌برهای صفحه‌کلید فهرست اسناد
        document.addEventListener('keydown', function (e) {
            var key = (e.key || '').toLowerCase();
            if ((e.ctrlKey || e.metaKey) && key === 'f') {
                e.preventDefault();
                if (qsInput) { qsInput.focus(); qsInput.select(); }
            } else if ((e.ctrlKey || e.metaKey) && key === 'enter') {
                e.preventDefault();
                if (state.selectedId) openTab('/Finance/Vouchers/Edit/' + state.selectedId, 'ویرایش سند', 'bi-pencil');
            } else if (key === 'insert' && !e.ctrlKey && !e.metaKey) {
                var tag = (document.activeElement && document.activeElement.tagName) || '';
                if (tag !== 'INPUT' && tag !== 'TEXTAREA' && tag !== 'SELECT') {
                    e.preventDefault();
                    var btnNew = $('btnNewVoucher');
                    if (btnNew) btnNew.click();
                }
            } else if (key === 'f5' || key === 'f12') {
                e.preventDefault();
                loadData();
            }
        });

        // جمع کل مبالغ (نوار وضعیت پایین)
        var totalAmountEl = document.createElement('span');
        totalAmountEl.id = 'vTotalAmount';
        totalAmountEl.className = 'rk-record-count';
        var statusBar = document.querySelector('.rk-bottom-status-bar');
        if (statusBar) statusBar.insertBefore(totalAmountEl, statusBar.firstChild);

        // گروه‌بندی: درگ عنوان ستون به پنل گروه‌بندی
        var groupPanel = $('rkGroupPanel');
        var groupedColumn = null;
        document.querySelectorAll('.rk-header-row th').forEach(function (th, idx) {
            th.setAttribute('draggable', 'true');
            th.addEventListener('dragstart', function (e) { e.dataTransfer.setData('text/plain', String(idx)); });
        });
        groupPanel.addEventListener('dragover', function (e) { e.preventDefault(); });
        groupPanel.addEventListener('drop', function (e) {
            e.preventDefault();
            groupedColumn = parseInt(e.dataTransfer.getData('text/plain'), 10);
            groupPanel.textContent = 'گروه‌بندی بر اساس: ' + document.querySelectorAll('.rk-header-row th')[groupedColumn].textContent.trim() + ' (برای حذف کلیک کنید)';
            groupPanel.classList.add('rk-grouped');
        });
        groupPanel.addEventListener('click', function () {
            if (groupedColumn === null) return;
            groupedColumn = null;
            groupPanel.textContent = 'جهت گروه‌بندی ستون مورد نظر را در این قسمت بندازید';
            groupPanel.classList.remove('rk-grouped');
        });
    }

    // ——— منوهای بازشو نوار ابزار ———
    function initMenus() {
        var pairs = [
            ['btnMoreTools', 'menuMoreTools'],
            ['btnApproveMenu', 'menuApprove'],
            ['btnColumnsDropdown', 'menuColumns'],
            ['btnAttachments', 'attachPanel']
        ];

        function closeAll(except) {
            pairs.forEach(function (p) {
                var menu = $(p[1]);
                if (menu && menu !== except) {
                    menu.hidden = true;
                    $(p[0]).setAttribute('aria-expanded', 'false');
                }
            });
        }

        pairs.forEach(function (p) {
            var btn = $(p[0]), menu = $(p[1]);
            if (!btn || !menu) return;
            btn.addEventListener('click', function (e) {
                e.stopPropagation();
                var willOpen = menu.hidden;
                closeAll(menu);
                menu.hidden = !willOpen;
                btn.setAttribute('aria-expanded', willOpen ? 'true' : 'false');
                if (willOpen && p[0] === 'btnAttachments') loadAttachments();
            });
        });

        document.addEventListener('click', function (e) {
            if (!e.target.closest('.rk-menu') && !e.target.closest('.rk-attach-panel')) closeAll(null);
        });
        document.addEventListener('keydown', function (e) { if (e.key === 'Escape') closeAll(null); });

        // ابزارهای بیشتر
        $('menuMoreTools').addEventListener('click', function (e) {
            var tool = e.target.getAttribute('data-tool');
            if (!tool) return;
            closeAll(null);
            if (tool === 'refresh') loadData();
            else if (tool === 'toggleFilter') document.querySelector('.rk-filter-row').classList.toggle('rk-filter-hidden');
            else if (tool === 'clearFilter') $('btnClearFilters').click();
            else if (tool === 'print') printList();
            else if (tool === 'excel') exportExcel();
            else if (tool === 'csv') exportCsv();
        });

        // فیلترها: کد وضعیت را به سرور بده (متن فارسی هم در سرور پذیرفته می‌شود)
        var statusInput = document.querySelector('.rk-f-cell input[data-filter="status"]');
        if (statusInput) {
            statusInput.setAttribute('list', 'rkStatusList');
            var dl = document.createElement('datalist');
            dl.id = 'rkStatusList';
            [['draft', 'موقت'], ['reviewed', 'بررسی شده'], ['approved', 'تأیید'], ['permanent', 'قطعی'], ['posted', 'ثبت شده'], ['cancelled', 'لغو شده']]
                .forEach(function (s) {
                    var opt = document.createElement('option');
                    opt.value = s[0];
                    opt.label = s[1];
                    dl.appendChild(opt);
                });
            document.querySelector('.rk-erp-window').appendChild(dl);
        }

        // تأیید: بررسی / تأیید / ثبت قطعی
        $('menuApprove').addEventListener('click', function (e) {
            var item = e.target.closest('[data-approve]');
            if (!item) return;
            closeAll(null);
            var action = item.getAttribute('data-approve');
            if (action === 'post') {
                postVoucherAction('post', { __confirm: true });
            } else {
                postVoucherAction(action, { __confirm: true });
            }
        });

        // ستون‌ها: نمایش/مخفی کردن ستون‌های جدول
        var menuCols = $('menuColumns');
        var headerCells = document.querySelectorAll('.rk-header-row th');
        headerCells.forEach(function (th, idx) {
            var label = document.createElement('label');
            label.className = 'rk-menu-item';
            var cb = document.createElement('input');
            cb.type = 'checkbox';
            cb.checked = true;
            cb.setAttribute('data-col', idx);
            cb.addEventListener('change', function () { toggleColumn(idx, cb.checked); });
            var span = document.createElement('span');
            span.textContent = th.textContent.trim();
            label.appendChild(cb);
            label.appendChild(span);
            menuCols.appendChild(label);
        });
        var sep = document.createElement('div');
        sep.className = 'rk-menu-sep';
        menuCols.appendChild(sep);
        var selectAll = document.createElement('button');
        selectAll.type = 'button';
        selectAll.className = 'rk-menu-item';
        selectAll.textContent = 'نمایش همه ستون‌ها';
        selectAll.addEventListener('click', function () {
            menuCols.querySelectorAll('input[data-col]').forEach(function (cb) {
                if (!cb.checked) { cb.checked = true; toggleColumn(parseInt(cb.getAttribute('data-col'), 10), true); }
            });
        });
        menuCols.appendChild(selectAll);
    }

    function toggleColumn(idx, show) {
        var table = $('voucherTable');
        table.querySelectorAll('tr').forEach(function (tr) {
            var cell = tr.children[idx];
            if (cell) cell.classList.toggle('rk-col-hidden', !show);
        });
    }

    // ——— پیوست‌ها ———
    function initAttachments() {
        $('btnUploadAttachment').addEventListener('click', uploadAttachment);
    }

    function loadAttachments() {
        var id = state.selectedId;
        var list = $('attachList');
        var hint = $('attachHint');
        hint.hidden = true;
        if (!id) {
            list.innerHTML = '<li class="rk-attach-empty">ابتدا یک سند را انتخاب کنید.</li>';
            $('attachPanelTitle').textContent = 'پیوست‌های سند';
            $('btnUploadAttachment').disabled = !id;
            return;
        }
        $('attachPanelTitle').textContent = 'پیوست‌های سند ' + (state.selectedVoucherNo || id);
        $('btnUploadAttachment').disabled = false;
        list.innerHTML = '<li class="rk-attach-empty">در حال دریافت...</li>';
        fetch('/api/vouchers/' + id + '/attachments')
            .then(function (res) { return res.json(); })
            .then(function (items) {
                if (!items || !items.length) {
                    list.innerHTML = '<li class="rk-attach-empty">پیوستی ثبت نشده است.</li>';
                    return;
                }
                list.innerHTML = items.map(function (a) {
                    return '<li><a href="/DocumentArchive/Download/' + a.id + '" target="_blank">' + escHtml(a.title || a.fileName) + '</a>' +
                        '<span>' + formatFileSize(a.fileSize) + '</span></li>';
                }).join('');
            })
            .catch(function () { list.innerHTML = '<li class="rk-attach-empty">خطا در دریافت پیوست‌ها.</li>'; });
    }

    function uploadAttachment() {
        var id = state.selectedId;
        var input = $('attachFileInput');
        var hint = $('attachHint');
        if (!id) { hint.hidden = false; hint.textContent = 'ابتدا یک سند را انتخاب کنید.'; return; }
        var file = input.files && input.files[0];
        if (!file) { hint.hidden = false; hint.textContent = 'ابتدا یک فایل انتخاب کنید.'; return; }
        hint.hidden = true;
        var btn = $('btnUploadAttachment');
        btn.disabled = true;
        var fd = new FormData();
        fd.append('file', file);
        fetch('/api/vouchers/' + id + '/attachments', {
            method: 'POST',
            headers: { 'RequestVerificationToken': getAntiForgeryToken() },
            body: fd
        })
            .then(function (res) {
                return res.json().then(function (data) {
                    if (!res.ok) throw new Error(data.message || 'خطا در بارگذاری پیوست');
                    return data;
                });
            })
            .then(function (data) {
                input.value = '';
                showToast(data.message || 'پیوست ثبت شد.');
                loadAttachments();
            })
            .catch(function (e) {
                hint.hidden = false;
                hint.textContent = e.message;
            })
            .then(function () { btn.disabled = false; });
    }

    function formatFileSize(bytes) {
        var b = Number(bytes) || 0;
        if (b < 1024) return b.toLocaleString('fa-IR') + ' بایت';
        if (b < 1024 * 1024) return (b / 1024).toFixed(1).toLocaleString('fa-IR') + ' KB';
        return (b / 1024 / 1024).toFixed(1).toLocaleString('fa-IR') + ' MB';
    }

    function toEnglishDigits(s) {
        return String(s || '').replace(/[۰-۹]/g, function (d) { return String(d.charCodeAt(0) - 1776); })
            .replace(/[٠-٩]/g, function (d) { return String(d.charCodeAt(0) - 1632); });
    }

    function showToast(msg, isError) {
        document.querySelectorAll('.rk-toast').forEach(function (t) { t.remove(); });
        var el = document.createElement('div');
        el.className = 'rk-toast' + (isError ? ' rk-toast-error' : '');
        el.textContent = msg;
        document.body.appendChild(el);
        setTimeout(function () { el.remove(); }, 3500);
    }

    // ——— یادآوری ———
    (function initReminder() {
        var btn = $('btnReminder');
        if (!btn) return;
        btn.addEventListener('click', function () {
            if (!state.selectedId) { showToast('ابتدا یک سند را انتخاب کنید.', true); return; }
            var note = prompt('متن یادآوری (اختیاری):') ?? '';
            if (note === null) return;
            fetch('/api/vouchers/' + state.selectedId + '/remind', {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'RequestVerificationToken': getAntiForgeryToken()
                },
                body: JSON.stringify({ reason: note })
            })
                .then(function (res) {
                    return res.json().then(function (data) {
                        if (!res.ok) throw new Error(data.message || 'خطا در ثبت یادآوری');
                        return data;
                    });
                })
                .then(function (data) { showToast(data.message || 'یادآوری ثبت شد.'); })
                .catch(function (e) { showToast(e.message, true); });
        });
    })();

    function exportCsv() {
        fetchAllRows().then(function (items) {
            if (!items.length) { showToast('موردی برای خروجی وجود ندارد.', true); return; }
            var esc = function (v) {
                var s = toEnglishDigits(String(v === null || v === undefined ? '' : v));
                return /[",\n]/.test(s) ? '"' + s.replace(/"/g, '""') + '"' : s;
            };
            var lines = [EXPORT_HEADERS.map(esc).join(',')].concat(items.map(function (v) {
                return [v.voucherNo, v.voucherDate, getStatusText(v.status), v.voucherType, v.description,
                    v.dailyNo, v.referenceNo, v.totalAmount || 0, v.createdBy, v.modifiedBy, v.checkedBy].map(esc).join(',');
            }));
            var blob = new Blob(['\uFEFF' + lines.join('\r\n')], { type: 'text/csv;charset=utf-8' });
            var a = document.createElement('a');
            a.href = URL.createObjectURL(blob);
            a.download = 'Vouchers.csv';
            document.body.appendChild(a);
            a.click();
            a.remove();
            URL.revokeObjectURL(a.href);
        }).catch(function (e) { showToast(e.message, true); });
    }

    function openTab(url, title, icon) {
        var tabManager = window.RhynoTabs || (window.parent && window.parent.RhynoTabs) || (window.top && window.top.RhynoTabs);
        if (tabManager && typeof tabManager.open === 'function') {
            tabManager.open(url, title, icon);
        } else {
            window.location.href = url;
        }
    }

    // دریافت همه ردیف‌های فیلترشده (برای خروجی)
    function fetchAllRows() {
        var params = new URLSearchParams();
        params.append('page', 1);
        params.append('pageSize', 5000);
        Object.keys(state.filters).forEach(function (k) {
            if (state.filters[k]) params.append(k, state.filters[k]);
        });
        return fetch('/api/vouchers/list?' + params.toString())
            .then(function (res) {
                if (!res.ok) throw new Error('خطا در دریافت اطلاعات');
                return res.json();
            })
            .then(function (data) { return data.items || []; });
    }

    var EXPORT_HEADERS = ['شماره سند', 'تاریخ', 'وضعیت', 'نوع سند', 'شرح', 'شماره روزنامه', 'شماره عطف', 'مبلغ سند', 'صادر کننده', 'آخرین تغییر دهنده', 'آخرین بررسی کننده'];

    function exportExcel() {
        fetchAllRows().then(function (items) {
            if (!items.length) { showToast('موردی برای خروجی وجود ندارد.', true); return; }
            var rowsHtml = items.map(function (v) { return exportRow(v, false); }).join('');
            var html = '<html xmlns:x="urn:schemas-microsoft-com:office:excel"><head><meta charset="UTF-8" />' +
                '<!--[if gte mso 9]><xml><x:ExcelWorkbook><x:ExcelWorksheets><x:ExcelWorksheet>' +
                '<x:Name>اسناد</x:Name><x:WorksheetOptions><x:DisplayRightToLeft/></x:WorksheetOptions>' +
                '</x:ExcelWorksheet></x:ExcelWorksheets></x:ExcelWorkbook></xml><![endif]--></head>' +
                '<body><table border="1"><thead><tr>' +
                EXPORT_HEADERS.map(function (h) { return '<th>' + h + '</th>'; }).join('') +
                '</tr></thead><tbody>' + rowsHtml + '</tbody></table></body></html>';
            var blob = new Blob(['\uFEFF' + html], { type: 'application/vnd.ms-excel;charset=utf-8' });
            var a = document.createElement('a');
            a.href = URL.createObjectURL(blob);
            a.download = 'Vouchers.xls';
            document.body.appendChild(a);
            a.click();
            a.remove();
            URL.revokeObjectURL(a.href);
        }).catch(function (e) { showToast(e.message, true); });
    }

    function exportRow(v, formatted) {
        return '<tr>' +
            '<td>' + escHtml(v.voucherNo) + '</td>' +
            '<td>' + escHtml(v.voucherDate) + '</td>' +
            '<td>' + escHtml(getStatusText(v.status)) + '</td>' +
            '<td>' + escHtml(v.voucherType) + '</td>' +
            '<td>' + escHtml(v.description) + '</td>' +
            '<td>' + escHtml(v.dailyNo) + '</td>' +
            '<td>' + escHtml(v.referenceNo) + '</td>' +
            '<td>' + (formatted ? formatNum(v.totalAmount || 0) : (v.totalAmount || 0)) + '</td>' +
            '<td>' + escHtml(v.createdBy) + '</td>' +
            '<td>' + escHtml(v.modifiedBy) + '</td>' +
            '<td>' + escHtml(v.checkedBy) + '</td>' +
            '</tr>';
    }

    function printList() {
        fetchAllRows().then(function (items) {
            if (!items.length) { showToast('موردی برای چاپ وجود ندارد.', true); return; }
            var rowsHtml = items.map(function (v) { return exportRow(v, true); }).join('');
            var win = window.open('', '_blank');
            if (!win) { showToast('اجازه باز کردن پنجره چاپ داده نشد.', true); return; }
            win.document.write(
                '<html dir="rtl"><head><meta charset="UTF-8" /><title>فهرست اسناد حسابداری</title>' +
                '<style>body{font-family:Tahoma,"Vazirmatn",sans-serif;font-size:12px;padding:16px;}' +
                'h2{text-align:center;margin:0 0 16px;}' +
                'table{width:100%;border-collapse:collapse;}th,td{border:1px solid #999;padding:4px 6px;text-align:center;}' +
                'th{background:#d4d4d4;}@page{size:A4 landscape;margin:12mm;}</style>' +
                '</head><body><h2>فهرست اسناد حسابداری</h2>' +
                '<table><thead><tr>' +
                EXPORT_HEADERS.map(function (h) { return '<th>' + h + '</th>'; }).join('') +
                '</tr></thead><tbody>' + rowsHtml + '</tbody></table>' +
                '<script>window.onload=function(){window.print();}<\/script></body></html>');
            win.document.close();
        }).catch(function (e) { showToast(e.message, true); });
    }

    function loadData() {
        var tbody = $('voucherTableBody');
        if (tbody) {
            tbody.innerHTML = '<tr><td colspan="11" class="rk-empty-cell" style="animation:rk-pulse 1.2s infinite;">در حال دریافت اسناد...</td></tr>';
        }

        var params = new URLSearchParams();
        params.append('page', state.page);
        params.append('pageSize', state.pageSize);

        Object.keys(state.filters).forEach(function (k) {
            if (state.filters[k]) params.append(k, state.filters[k]);
        });
        if (state.filters.quickSearch) params.append('quickSearch', state.filters.quickSearch);

        fetch('/api/vouchers/list?' + params.toString())
            .then(function (res) {
                if (!res.ok) {
                    return res.json().then(function (err) {
                        throw new Error(err.detail || err.message || 'خطا در دریافت اطلاعات');
                    });
                }
                return res.json();
            })
            .then(function (data) {
                state.totalCount = data.totalCount || 0;
                state.lastItems = data.items || [];
                renderTable(data.items || []);
                renderTotalAmount();
                updatePager();
            })
            .catch(function (error) {
                if (tbody) {
                    tbody.innerHTML = '<tr><td colspan="11" class="rk-error-cell">⚠ ' + escHtml(error.message) + '</td></tr>';
                }
                updatePager();
            });
    }

    function renderTotalAmount() {
        var el = $('vTotalAmount');
        if (!el) return;
        var items = state.lastItems || [];
        var sum = items.reduce(function (s, v) { return s + (Number(v.totalAmount) || 0); }, 0);
        el.textContent = 'جمع مبالغ صفحه: ' + formatNum(sum);
    }

    function renderTable(items) {
        var tbody = $('voucherTableBody');
        if (!tbody) return;

        if (!items || items.length === 0) {
            tbody.innerHTML = '<tr><td colspan="11" class="rk-empty-cell">هیچ سندی یافت نشد.</td></tr>';
            return;
        }

        tbody.innerHTML = items.map(function (v) {
            var statusClass = 'status-' + (v.status || 'draft').toLowerCase();
            var statusText = getStatusText(v.status);
            return '<tr data-id="' + v.id + '" data-status="' + escHtml(v.status || 'draft') + '">' +
                '<td class="col-num">' + escHtml(v.voucherNo) + '</td>' +
                '<td class="col-num">' + escHtml(v.voucherDate) + '</td>' +
                '<td><span class="' + statusClass + '">' + statusText + '</span></td>' +
                '<td>' + escHtml(v.voucherType) + '</td>' +
                '<td style="text-align:right;" title="' + escHtml(v.description) + '">' + escHtml(v.description) + '</td>' +
                '<td class="col-num">' + escHtml(v.dailyNo) + '</td>' +
                '<td class="col-num">' + escHtml(v.referenceNo) + '</td>' +
                '<td>' + formatNum(v.totalAmount || 0) + '</td>' +
                '<td>' + escHtml(v.createdBy) + '</td>' +
                '<td>' + escHtml(v.modifiedBy) + '</td>' +
                '<td>' + escHtml(v.checkedBy) + '</td>' +
                '</tr>';
        }).join('');

        tbody.querySelectorAll('tr').forEach(function (row) {
            if (!row.getAttribute('data-id')) return;
            row.addEventListener('dblclick', function () {
                openTab('/Finance/Vouchers/Edit/' + row.getAttribute('data-id'), 'ویرایش سند', 'bi-pencil');
            });
            row.addEventListener('click', function () {
                selectRow(row);
            });
        });
    }

    function selectRow(row) {
        var tbody = $('voucherTableBody');
        tbody.querySelectorAll('tr').forEach(function (r) { r.classList.remove('selected'); });
        row.classList.add('selected');
        state.selectedId = row.getAttribute('data-id');
        state.selectedStatus = (row.getAttribute('data-status') || '').toLowerCase();
        state.selectedVoucherNo = row.children[0] ? row.children[0].textContent.trim() : '';
        ['btnEditVoucher', 'btnDeleteVoucher'].forEach(function (id) {
            var b = $(id);
            b.classList.remove('rk-disabled');
            b.disabled = false;
        });
    }

    function getAntiForgeryToken() {
        var el = document.querySelector('input[name="__RequestVerificationToken"]');
        return el ? el.value : '';
    }

    function postVoucherAction(action, body) {
        var id = state.selectedId;
        if (!id) { showToast('ابتدا یک سند را انتخاب کنید.', true); return; }
        if (!confirm('آیا از انجام این عملیات اطمینان دارید؟')) return;

        fetch('/api/vouchers/' + id + '/' + action, {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json',
                'RequestVerificationToken': getAntiForgeryToken()
            },
            body: JSON.stringify(body || {})
        })
            .then(function (res) {
                return res.json().then(function (data) {
                    if (!res.ok) throw new Error(data.message || 'خطا در انجام عملیات');
                    return data;
                });
            })
            .then(function (data) {
                showToast(data.message || 'عملیات با موفقیت انجام شد.');
                loadData();
            })
            .catch(function (e) { showToast(e.message, true); });
    }

    function updatePager() {
        var maxPage = Math.ceil(state.totalCount / state.pageSize) || 1;
        var countEl = $('vTotalInfo');
        var pageEl = $('vCurrentPage');
        var prev = $('btnPrevPage');
        var next = $('btnNextPage');
        if (countEl) countEl.textContent = state.totalCount.toLocaleString('fa-IR') + ' مورد';
        if (pageEl) pageEl.textContent = 'صفحه ' + state.page.toLocaleString('fa-IR') + ' از ' + maxPage.toLocaleString('fa-IR');
        if (prev) prev.disabled = state.page <= 1;
        if (next) next.disabled = state.page >= maxPage;
    }

    function getStatusText(s) {
        var map = { draft: 'موقت', reviewed: 'بررسی شده', approved: 'تأیید', permanent: 'قطعی', posted: 'ثبت شده', reversed: 'برگشت', cancelled: 'لغو شده', rejected: 'رد شده' };
        return map[(s || 'draft').toLowerCase()] || s;
    }

    function formatNum(n) { return Number(n).toLocaleString('fa-IR'); }

    function escHtml(s) {
        if (s === null || s === undefined) return '';
        var d = document.createElement('div');
        d.textContent = String(s);
        return d.innerHTML;
    }

    return {
        init: init,
        reload: loadData,
        getSelectedId: function () { return state.selectedId; },
        getSelectedStatus: function () { return state.selectedStatus; },
        voidSelected: function (reason) { postVoucherAction('void', { reason: reason }); },
        copySelected: function () { postVoucherAction('copy', {}); }
    };
})();

(function () {
    function $(id) { return document.getElementById(id); }

    var btnNew = $('btnNewVoucher');
    if (btnNew) {
        btnNew.addEventListener('click', function (e) {
            e.preventDefault();
            var tabManager = window.RhynoTabs || (window.parent && window.parent.RhynoTabs) || (window.top && window.top.RhynoTabs);
            if (tabManager && typeof tabManager.open === 'function') {
                tabManager.open('/Finance/Vouchers/Create', 'صدور سند حسابداری', 'bi-file-earmark-plus');
            } else {
                window.location.href = '/Finance/Vouchers/Create';
            }
        });
    }

    var btnEdit = $('btnEditVoucher');
    if (btnEdit) {
        btnEdit.addEventListener('click', function () {
            var id = VoucherGrid.getSelectedId();
            if (!id) { alert('ابتدا یک سند را انتخاب کنید.'); return; }
            var tabManager = window.RhynoTabs || (window.parent && window.parent.RhynoTabs) || (window.top && window.top.RhynoTabs);
            if (tabManager && typeof tabManager.open === 'function') {
                tabManager.open('/Finance/Vouchers/Edit/' + id, 'ویرایش سند', 'bi-pencil');
            } else {
                window.location.href = '/Finance/Vouchers/Edit/' + id;
            }
        });
    }

    var btnDelete = $('btnDeleteVoucher');
    if (btnDelete) {
        btnDelete.addEventListener('click', function () {
            var id = VoucherGrid.getSelectedId();
            if (!id) { alert('ابتدا یک سند را انتخاب کنید.'); return; }
            var reason = prompt('دلیل ابطال سند (اختیاری):') ?? '';
            if (reason === null) return;
            VoucherGrid.voidSelected(reason);
        });
    }

    var btnCopy = document.querySelector('button[title="کپی سند"]');
    if (btnCopy) {
        btnCopy.addEventListener('click', function () {
            VoucherGrid.copySelected();
        });
    }
})();
