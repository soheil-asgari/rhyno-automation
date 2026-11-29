/**
 * ─────────────────────────────────────────────────────────────────
 *  Contracting Module — Dashboard & Projects List (Vanilla JS)
 *  RTL, Glassmorphic, Tab-Integrated, Zero-Dependency
 * ─────────────────────────────────────────────────────────────────
 */
(function () {
    'use strict';

    function getAntiForgeryToken() {
        var el = document.querySelector('input[name="__RequestVerificationToken"]') ||
                 document.querySelector('meta[name="request-verification-token"]');
        return el ? (el.value || el.getAttribute('content')) : '';
    }

    function openTab(url, title, icon) {
        if (window.RhynoTabs && typeof window.RhynoTabs.open === 'function') {
            window.RhynoTabs.open(url, title, icon);
        } else if (window.parent && window.parent.RhynoTabs && typeof window.parent.RhynoTabs.open === 'function') {
            window.parent.RhynoTabs.open(url, title, icon);
        } else {
            window.location.href = url;
        }
    }

    function showToast(message, isError) {
        var existing = document.getElementById('contractingToast');
        if (existing) existing.remove();

        var toast = document.createElement('div');
        toast.id = 'contractingToast';
        toast.className = 'fixed bottom-5 left-5 z-50 flex items-center gap-2 px-4 py-2.5 rounded-xl shadow-xl text-xs font-medium text-white transition-all transform duration-300 ' +
            (isError ? 'bg-rose-600' : 'bg-emerald-600');
        toast.innerHTML = (isError ? '<i class="bi bi-exclamation-circle-fill"></i>' : '<i class="bi bi-check-circle-fill"></i>') +
            '<span>' + message + '</span>';
        document.body.appendChild(toast);

        setTimeout(function () {
            toast.style.opacity = '0';
            setTimeout(function () { toast.remove(); }, 300);
        }, 4000);
    }

    // ── Table Filtering & Search ────────────────────────────────────
    function initFilters() {
        var searchInput = document.getElementById('contractSearchInput');
        var healthSelect = document.getElementById('healthFilterSelect');
        var statusSelect = document.getElementById('statusFilterSelect');

        function applyClientFilter() {
            var term = (searchInput ? searchInput.value : '').trim().toLowerCase();
            var health = healthSelect ? healthSelect.value : '';
            var status = statusSelect ? statusSelect.value : '';

            var rows = document.querySelectorAll('#contractsTableBody tr[data-contract-row]');
            var visibleCount = 0;

            rows.forEach(function (row) {
                var text = (row.getAttribute('data-search') || '').toLowerCase();
                var rowHealth = row.getAttribute('data-health') || '';
                var rowStatus = row.getAttribute('data-status') || '';

                var matchTerm = !term || text.indexOf(term) >= 0;
                var matchHealth = !health || rowHealth === health;
                var matchStatus = !status || rowStatus === status;

                if (matchTerm && matchHealth && matchStatus) {
                    row.style.display = '';
                    visibleCount++;
                } else {
                    row.style.display = 'none';
                }
            });

            var emptyRow = document.getElementById('noResultsRow');
            if (emptyRow) {
                emptyRow.style.display = (visibleCount === 0 && rows.length > 0) ? '' : 'none';
            }
        }

        if (searchInput) {
            searchInput.addEventListener('input', applyClientFilter);
        }
        if (healthSelect) {
            healthSelect.addEventListener('change', applyClientFilter);
        }
        if (statusSelect) {
            statusSelect.addEventListener('change', applyClientFilter);
        }
    }

    // ── Action Handlers ─────────────────────────────────────────────
    function initActions() {
        // Tab-opening buttons
        document.addEventListener('click', function (e) {
            var openCockpitBtn = e.target.closest('[data-open-cockpit]');
            if (openCockpitBtn) {
                e.preventDefault();
                var url = openCockpitBtn.getAttribute('href');
                var title = openCockpitBtn.getAttribute('data-title') || 'کاک‌پیت پیمان';
                openTab(url, title, 'bi-speedometer2');
                return;
            }

            var openEditBtn = e.target.closest('[data-open-edit]');
            if (openEditBtn) {
                e.preventDefault();
                var editUrl = openEditBtn.getAttribute('href');
                var editTitle = openEditBtn.getAttribute('data-title') || 'ویرایش پیمان';
                openTab(editUrl, editTitle, 'bi-pencil-square');
                return;
            }

            var openCreateBtn = e.target.closest('[data-open-create]');
            if (openCreateBtn) {
                e.preventDefault();
                var createUrl = openCreateBtn.getAttribute('href');
                openTab(createUrl, 'قرارداد پیمانکاری جدید', 'bi-file-earmark-plus');
                return;
            }

            // Quick Insurance Entry Link
            var quickInsBtn = e.target.closest('[data-quick-insurance]');
            if (quickInsBtn) {
                e.preventDefault();
                var contractId = quickInsBtn.getAttribute('data-contract-id');
                var contractTitle = quickInsBtn.getAttribute('data-contract-title') || 'پیمان';
                openTab('/Contracting/Details/' + contractId + '#insurance', contractTitle + ' - دفتر بیمه', 'bi-shield-check');
                return;
            }

            // Delete contract with confirmation
            var deleteBtn = e.target.closest('[data-delete-contract]');
            if (deleteBtn) {
                e.preventDefault();
                var id = deleteBtn.getAttribute('data-delete-contract');
                var number = deleteBtn.getAttribute('data-contract-number') || '';

                if (!confirm('آیا از حذف قرارداد پیمانکاری «' + number + '» اطمینان دارید؟ این عملیات قابل بازگشت نیست.')) {
                    return;
                }

                var token = getAntiForgeryToken();
                var formData = new FormData();
                formData.append('id', id);

                fetch('/Contracting/Delete/' + id, {
                    method: 'POST',
                    headers: {
                        'RequestVerificationToken': token,
                        'X-Requested-With': 'XMLHttpRequest'
                    },
                    body: formData
                })
                .then(function (res) { return res.json(); })
                .then(function (data) {
                    if (data.success) {
                        showToast(data.message || 'قرارداد با موفقیت حذف گردید.');
                        var row = document.querySelector('tr[data-contract-id="' + id + '"]');
                        if (row) row.remove();
                    } else {
                        showToast(data.message || 'خطا در حذف قرارداد.', true);
                    }
                })
                .catch(function (err) {
                    showToast('خطای شبکه در ارتباط با سرور: ' + err.message, true);
                });
            }
        });
    }

    // ── Filter Submit Button: keep label/icon visible while loading ──
    function initFilterSubmit() {
        var form = document.querySelector('form.cnt-filter-grid');
        var btn = document.getElementById('applyFilterBtn');
        if (!form || !btn) return;

        form.addEventListener('submit', function () {
            if (btn.dataset.busy === '1') return;
            btn.dataset.busy = '1';
            btn.classList.add('is-active');
            btn.setAttribute('aria-busy', 'true');
            var label = btn.querySelector('span');
            if (label) label.textContent = 'در حال اعمال...';
            var icon = btn.querySelector('i');
            if (icon) icon.className = 'bi bi-arrow-repeat text-white';
        });
    }

    document.addEventListener('DOMContentLoaded', function () {
        initFilters();
        initActions();
        initFilterSubmit();
    });
})();
