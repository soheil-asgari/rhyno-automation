/**
 * ─────────────────────────────────────────────────────────────────
 *  Contracting Module — 7-Tab Comprehensive Contract Cockpit
 *  Vanilla JS, Zero-Reload Sub-Tabs, Live Overrun Guard & Modals
 * ─────────────────────────────────────────────────────────────────
 */
(function () {
    'use strict';

    // ── Number & Currency Utilities ─────────────────────────────────
    function cleanNumber(str) {
        if (!str) return 0;
        var s = String(str)
            .replace(/[۰-۹]/g, function (d) { return String.fromCharCode(d.charCodeAt(0) - 1728); })
            .replace(/[٠-٩]/g, function (d) { return String.fromCharCode(d.charCodeAt(0) - 1584); })
            .replace(/,/g, '')
            .replace(/\s+/g, '');
        var num = parseFloat(s);
        return isNaN(num) ? 0 : num;
    }

    function formatRial(num) {
        if (num == null || isNaN(num)) return '۰ ریال';
        var rounded = Math.round(num);
        return rounded.toLocaleString('en-US') + ' ریال';
    }

    function formatNumberWithCommas(str) {
        var clean = String(str || '').replace(/,/g, '').replace(/\D/g, '');
        if (!clean) return '';
        return clean.replace(/\B(?=(\d{3})+(?!\d))/g, ',');
    }

    function getContractId() {
        var root = document.getElementById('contractCockpitApp');
        return root ? parseInt(root.getAttribute('data-contract-id'), 10) : 0;
    }

    function getAntiForgeryToken() {
        var tokenInput = document.querySelector('input[name="__RequestVerificationToken"]');
        return tokenInput ? tokenInput.value : '';
    }

    // ── Toast Notifications ─────────────────────────────────────────
    function showNotification(message, type) {
        if (window.Rhyno && typeof window.Rhyno.showToast === 'function') {
            window.Rhyno.showToast(message, type);
            return;
        }

        var toastContainer = document.getElementById('cockpitToastContainer');
        if (!toastContainer) {
            toastContainer = document.createElement('div');
            toastContainer.id = 'cockpitToastContainer';
            toastContainer.className = 'fixed bottom-5 left-5 z-50 flex flex-col gap-2 max-w-sm pointer-events-none';
            document.body.appendChild(toastContainer);
        }

        var toast = document.createElement('div');
        var isError = type === 'error';
        var isSuccess = type === 'success';

        var bg = isError ? 'bg-rose-600 text-white' : (isSuccess ? 'bg-emerald-600 text-white' : 'bg-slate-800 text-white');
        toast.className = 'p-3 rounded-xl shadow-lg text-xs font-medium flex items-center gap-2 pointer-events-auto transition-all duration-300 transform translate-y-2 opacity-0 ' + bg;
        toast.innerHTML = '<i class="bi ' + (isError ? 'bi-exclamation-triangle-fill' : (isSuccess ? 'bi-check-circle-fill' : 'bi-info-circle-fill')) + '"></i><span>' + message + '</span>';

        toastContainer.appendChild(toast);
        setTimeout(function () {
            toast.classList.remove('translate-y-2', 'opacity-0');
        }, 10);

        setTimeout(function () {
            toast.classList.add('opacity-0', 'translate-y-2');
            setTimeout(function () {
                if (toast.parentNode) toast.parentNode.removeChild(toast);
            }, 300);
        }, 4000);
    }

    // ── 7-Tab Navigation ────────────────────────────────────────────
    function initTabs() {
        var tabButtons = document.querySelectorAll('#cockpitTabs .tab-btn');
        var panes = document.querySelectorAll('#tabsContent .tab-pane');

        var ACTIVE_CLASSES = ['font-bold', 'text-blue-600', 'dark:text-blue-400', 'bg-blue-50', 'dark:bg-blue-900/30', 'border-blue-200', 'dark:border-blue-800'];
        var INACTIVE_CLASSES = ['text-slate-500', 'dark:text-slate-400', 'bg-white', 'dark:bg-slate-800', 'border-slate-200', 'dark:border-slate-700'];

        function activateTab(targetId) {
            tabButtons.forEach(function (btn) {
                var btnTarget = btn.getAttribute('data-target');
                if (btnTarget === targetId) {
                    btn.classList.remove.apply(btn.classList, INACTIVE_CLASSES);
                    btn.classList.add.apply(btn.classList, ACTIVE_CLASSES);
                } else {
                    btn.classList.remove.apply(btn.classList, ACTIVE_CLASSES);
                    btn.classList.add.apply(btn.classList, INACTIVE_CLASSES);
                }
            });

            panes.forEach(function (pane) {
                if (pane.id === targetId) {
                    pane.classList.remove('hidden');
                } else {
                    pane.classList.add('hidden');
                }
            });

            // Update URL hash without causing scroll jump
            if (history.replaceState) {
                history.replaceState(null, null, '#' + targetId.replace('tab-', ''));
            }
        }

        tabButtons.forEach(function (btn) {
            btn.addEventListener('click', function (e) {
                e.preventDefault();
                var targetId = btn.getAttribute('data-target');
                if (targetId) activateTab(targetId);
            });
        });

        // Hash navigation on load
        var hash = window.location.hash ? window.location.hash.substring(1) : '';
        if (hash) {
            var targetId = hash.startsWith('tab-') ? hash : 'tab-' + hash;
            var matchingPane = document.getElementById(targetId);
            if (matchingPane) {
                activateTab(targetId);
            }
        }
    }

    // ── Live Overrun Guard for Monthly Insurance ───────────────────
    var previewTimeout = null;
    function setupInsuranceOverrunGuard() {
        var amountInput = document.getElementById('newInsuranceAmountDisplay');
        var rawAmountInput = document.getElementById('newInsuranceAmount');
        var warningBox = document.getElementById('insuranceOverrunAlert');
        var exceedAmountText = document.getElementById('overrunExceedAmount');
        var ackContainer = document.getElementById('overrunAckContainer');
        var normalCreditInfo = document.getElementById('normalCreditInfo');
        var newRemainingCreditText = document.getElementById('newRemainingCreditText');

        if (!amountInput || !rawAmountInput) return;

        amountInput.addEventListener('input', function () {
            var val = amountInput.value;
            var num = cleanNumber(val);
            rawAmountInput.value = num > 0 ? num : '';
            amountInput.value = formatNumberWithCommas(val);

            if (previewTimeout) clearTimeout(previewTimeout);
            previewTimeout = setTimeout(function () {
                var contractId = getContractId();
                if (!contractId || num <= 0) {
                    if (warningBox) warningBox.classList.add('hidden');
                    if (ackContainer) ackContainer.classList.add('hidden');
                    if (normalCreditInfo) normalCreditInfo.classList.add('hidden');
                    return;
                }

                fetch('/Contracting/Insurance/Preview', {
                    method: 'POST',
                    headers: {
                        'Content-Type': 'application/json',
                        'RequestVerificationToken': getAntiForgeryToken()
                    },
                    body: JSON.stringify({
                        contractId: contractId,
                        proposedAmount: num
                    })
                })
                    .then(readJsonSafely)
                    .then(function (res) {
                        if (!res || !res.success || !res.data) return;
                        var preview = res.data;

                        if (preview.willExceedCeiling) {
                            if (warningBox) {
                                warningBox.classList.remove('hidden');
                                if (exceedAmountText) {
                                    exceedAmountText.textContent = formatRial(preview.exceedAmount);
                                }
                            }
                            if (ackContainer) ackContainer.classList.remove('hidden');
                            if (normalCreditInfo) normalCreditInfo.classList.add('hidden');
                        } else {
                            if (warningBox) warningBox.classList.add('hidden');
                            if (ackContainer) ackContainer.classList.add('hidden');
                            if (normalCreditInfo) {
                                normalCreditInfo.classList.remove('hidden');
                                if (newRemainingCreditText) {
                                    newRemainingCreditText.textContent = formatRial(preview.newRemainingRialCredit) + ' (' + (preview.newUsagePercent || 0).toFixed(1) + '٪ مصرف)';
                                }
                            }
                        }
                    })
                    .catch(function (err) {
                        console.error('Overrun preview error:', err);
                    });
            }, 350);
        });
    }

    // ── Robust fetch → JSON (never throws "Failed to fetch" on HTML/validation) ──
    function readJsonSafely(res) {
        var contentType = (res.headers.get('Content-Type') || '').toLowerCase();

        if (contentType.indexOf('application/json') >= 0) {
            return res.json().catch(function () {
                return { success: false, message: 'پاسخ سرور قابل خواندن نبود.' };
            });
        }

        // Non-JSON response (HTML error page, 419 anti-forgery, 500 page...)
        return res.text().then(function (text) {
            var message = res.ok
                ? 'پاسخ سرور JSON نبود.'
                : 'خطای سرور (کد ' + res.status + '). لطفاً دوباره تلاش کنید.';
            if (res.status === 400 || res.status === 419 || res.status === 403) {
                message = 'نشست شما منقضی شده یا درخواست نامعتبر است. صفحه را دوباره بارگذاری کنید.';
            }
            if (text && text.length < 300 && text.indexOf('<') < 0) {
                message = text;
            }
            return { success: false, message: message };
        });
    }

    function postFormJson(url, formData, token) {
        return fetch(url, {
            method: 'POST',
            headers: { 'RequestVerificationToken': token },
            body: formData
        })
            .then(readJsonSafely)
            .catch(function (err) {
                console.error('[postFormJson]', url, err);
                return { success: false, message: 'خطای شبکه یا قطع ارتباط با سرور.' };
            });
    }

    function faDigits(value) {
        return String(value == null ? '' : value).replace(/[0-9]/g, function (d) {
            return String.fromCharCode(d.charCodeAt(0) + 1728);
        });
    }

    function setText(id, text) {
        var el = document.getElementById(id);
        if (el) el.textContent = text;
    }

    // ── Immediate KPI / Credit Bar / Table Refresh After Save ───────
    function refreshInsuranceUi(payload) {
        if (!payload) return;

        var summary = payload.creditSummary;
        var health = payload.health || (summary ? {
            status: summary.healthStatus,
            title: summary.healthStatusTitle,
            usagePercent: summary.rialUsagePercent,
            isOverrun: summary.isOverrun,
            overrunAmount: summary.overrunAmount,
            totalCeiling: summary.totalInsuranceCeiling,
            totalUsed: summary.totalUsedInsurance,
            remainingCredit: summary.remainingRialCredit
        } : null);

        if (health) {
            var usage = Number(health.usagePercent || 0);
            var capped = Math.min(100, Math.max(0, usage));

            setText('creditUsagePercent', faDigits(usage.toFixed(1)) + '٪');
            setText('creditUsedAmount', faDigits(formatRial(health.totalUsed)));
            setText('creditRemainingAmount', faDigits(formatRial(health.remainingCredit)));
            setText('creditLimitAmount', faDigits(formatRial(health.totalCeiling)));

            setText('tabCreditLimit', formatRial(health.totalCeiling));
            setText('tabCreditUsed', formatRial(health.totalUsed));
            setText('tabCreditRemaining', formatRial(health.remainingCredit));

            var bar = document.getElementById('creditUsageBar');
            if (bar) {
                bar.style.width = capped + '%';
                bar.classList.remove('bg-emerald-500', 'bg-amber-500', 'bg-rose-500', 'bg-purple-600');
                var statusKey = String(health.status || '').toLowerCase();
                var barClass = 'bg-emerald-500';
                if (health.isOverrun || statusKey === 'overrun' || statusKey === '4') {
                    barClass = 'bg-purple-600';
                } else if (statusKey === 'critical' || statusKey === '3') {
                    barClass = 'bg-rose-500';
                } else if (statusKey === 'warning' || statusKey === '2') {
                    barClass = 'bg-amber-500';
                }
                bar.classList.add(barClass);
            }

            var badge = document.getElementById('creditHealthBadge');
            if (badge) {
                badge.classList.remove('bg-emerald-100', 'text-emerald-800', 'bg-amber-100', 'text-amber-800',
                    'bg-rose-100', 'text-rose-800', 'bg-purple-100', 'text-purple-800',
                    'dark:bg-emerald-900/30', 'dark:text-emerald-300', 'dark:bg-amber-900/30', 'dark:text-amber-300',
                    'dark:bg-rose-900/30', 'dark:text-rose-300', 'dark:bg-purple-900/30', 'dark:text-purple-300');
                var statusKey2 = String(health.status || '').toLowerCase();
                if (health.isOverrun || statusKey2 === 'overrun' || statusKey2 === '4') {
                    badge.classList.add('bg-purple-100', 'text-purple-800', 'dark:bg-purple-900/30', 'dark:text-purple-300');
                } else if (statusKey2 === 'critical' || statusKey2 === '3') {
                    badge.classList.add('bg-rose-100', 'text-rose-800', 'dark:bg-rose-900/30', 'dark:text-rose-300');
                } else if (statusKey2 === 'warning' || statusKey2 === '2') {
                    badge.classList.add('bg-amber-100', 'text-amber-800', 'dark:bg-amber-900/30', 'dark:text-amber-300');
                } else {
                    badge.classList.add('bg-emerald-100', 'text-emerald-800', 'dark:bg-emerald-900/30', 'dark:text-emerald-300');
                }
                badge.textContent = health.title || 'وضعیت مطلوب';
            }
        }

        // Append / update the ledger row immediately (no reload needed)
        var entry = payload.data;
        if (entry && entry.id) {
            var tbody = document.getElementById('insuranceEntriesBody');
            if (tbody) {
                var emptyRow = document.getElementById('insuranceEmptyRow');
                if (emptyRow) emptyRow.remove();

                var existing = tbody.querySelector('tr[data-entry-id="' + entry.id + '"]');
                if (existing) existing.remove();

                var statusKey3 = String(entry.status || '').toLowerCase();
                var statusLabel = entry.statusLabel || entry.status || '';
                var statusClass = 'bg-slate-100 text-slate-700 dark:bg-slate-700/50 dark:text-slate-300';
                if (entry.exceedsCreditWarning || statusKey3 === 'overrunapproved' || statusKey3 === '4') {
                    statusClass = 'bg-purple-100 text-purple-800 dark:bg-purple-900/40 dark:text-purple-300';
                } else if (statusKey3 === 'paid' || statusKey3 === '3') {
                    statusClass = 'bg-emerald-100 text-emerald-800 dark:bg-emerald-900/40 dark:text-emerald-300';
                } else if (statusKey3 === 'submitted' || statusKey3 === '2') {
                    statusClass = 'bg-blue-100 text-blue-800 dark:bg-blue-900/40 dark:text-blue-300';
                }

                var tr = document.createElement('tr');
                tr.className = 'hover:bg-slate-50 dark:hover:bg-slate-700/30';
                tr.setAttribute('data-entry-id', entry.id);
                tr.innerHTML =
                    '<td class="p-3 font-semibold text-slate-900 dark:text-white"></td>' +
                    '<td class="p-3 font-mono tabular-nums text-slate-700 dark:text-slate-300"></td>' +
                    '<td class="p-3 font-mono tabular-nums"></td>' +
                    '<td class="p-3 font-mono tabular-nums"></td>' +
                    '<td class="p-3 font-mono font-bold text-blue-600 dark:text-blue-400 tabular-nums"></td>' +
                    '<td class="p-3"><span class="px-2 py-0.5 rounded text-[10px] font-semibold ' + statusClass + '"></span></td>' +
                    '<td class="p-3"><span class="text-slate-400">-</span></td>' +
                    '<td class="p-3 text-center"><button type="button" class="p-1 text-rose-600 hover:bg-rose-50 dark:hover:bg-rose-950/40 rounded transition" title="حذف ردیف"><i class="bi bi-trash"></i></button></td>';

                var cells = tr.querySelectorAll('td');
                cells[0].textContent = entry.periodLabel || '';
                cells[1].textContent = entry.listReceiptNumber || '-';
                cells[2].textContent = faDigits(entry.insuredPersonnelCount || 0) + ' نفر';
                cells[3].textContent = formatRial(entry.totalInsurableWages).replace(' ریال', '');
                cells[4].textContent = formatRial(entry.declaredInsuranceAmount).replace(' ریال', '');
                cells[5].querySelector('span').textContent = statusLabel;
                if (entry.receiptFilePath) {
                    cells[6].innerHTML = '<a href="' + entry.receiptFilePath + '" target="_blank" class="text-blue-600 dark:text-blue-400 hover:underline flex items-center gap-1"><i class="bi bi-file-earmark-arrow-down"></i><span>دانلود فیش</span></a>';
                }
                var delBtn = cells[7].querySelector('button');
                if (delBtn) {
                    delBtn.addEventListener('click', function () { window.deleteInsuranceEntry(entry.id); });
                }

                tbody.insertBefore(tr, tbody.firstChild);
            }

            var counter = document.getElementById('insuranceEntriesCount');
            if (counter) {
                var current = parseInt(counter.textContent.replace(/[^\d]/g, ''), 10) || 0;
                counter.textContent = String(current + 1);
            }
        }

        // Overrun warning surfacing after save
        if (health && health.isOverrun) {
            showNotification('توجه: مصرف بیمه از سقف ۶.۶٪ عبور کرد (مازاد ' + formatRial(health.overrunAmount) + ').', 'error');
        }
    }

    // ── Monthly Insurance Entry Submissions ─────────────────────────
    window.openNewInsuranceModal = function () {
        var modal = document.getElementById('newInsuranceModal');
        if (modal) modal.classList.remove('hidden');
    };

    window.closeInsuranceModal = function () {
        var modal = document.getElementById('newInsuranceModal');
        if (modal) modal.classList.add('hidden');
    };

    window.submitInsuranceEntryForm = function (e) {
        if (e) e.preventDefault();
        var form = document.getElementById('insuranceEntryForm');
        if (!form) return;

        var submitBtn = document.getElementById('insuranceSubmitBtn');
        if (submitBtn && submitBtn.dataset.busy === '1') return;
        if (submitBtn) {
            submitBtn.dataset.busy = '1';
            submitBtn.disabled = true;
            submitBtn.classList.add('is-loading');
            var lbl = submitBtn.querySelector('span');
            if (lbl) lbl.textContent = 'در حال ثبت...';
        }

        function resetSubmit() {
            if (!submitBtn) return;
            submitBtn.dataset.busy = '0';
            submitBtn.disabled = false;
            submitBtn.classList.remove('is-loading');
            var lbl2 = submitBtn.querySelector('span');
            if (lbl2) lbl2.textContent = 'ثبت ردیف بیمه';
        }

        var formData = new FormData(form);
        var token = getAntiForgeryToken();

        postFormJson('/Contracting/Insurance/Save', formData, token)
            .then(function (res) {
                if (res.success) {
                    showNotification(res.message || 'ردیف بیمه با موفقیت ثبت شد.', 'success');
                    refreshInsuranceUi(res);
                    window.closeInsuranceModal();
                    form.reset();
                    resetSubmit();
                    return;
                }

                if (res.requiresAcknowledgment) {
                    if (res.canAcknowledge) {
                        var ack = confirm((res.message || '') + '\nآیا مایل به تایید و ثبت با وجود مازاد سقف بیمه هستید؟');
                        if (ack) {
                            formData.set('IsOverrunAcknowledged', 'true');
                            return postFormJson('/Contracting/Insurance/Save', formData, token)
                                .then(function (r2) {
                                    if (r2.success) {
                                        showNotification('ردیف بیمه با تایید مازاد سقف ثبت شد.', 'success');
                                        refreshInsuranceUi(r2);
                                        window.closeInsuranceModal();
                                        form.reset();
                                    } else {
                                        showNotification(r2.message || 'خطا در ثبت ردیف بیمه.', 'error');
                                    }
                                    resetSubmit();
                                });
                        }
                        resetSubmit();
                        return;
                    }
                    showNotification(res.message || 'ثبت نیازمند تایید مازاد سقف بیمه است.', 'error');
                    resetSubmit();
                    return;
                }

                showNotification(res.message || 'خطا در ثبت ردیف بیمه.', 'error');
                resetSubmit();
            })
            .catch(function (err) {
                console.error('[submitInsuranceEntryForm]', err);
                showNotification('خطای غیرمنتظره در ثبت ردیف بیمه.', 'error');
                resetSubmit();
            });
    };

    window.deleteInsuranceEntry = function (entryId) {
        if (!confirm('آیا از حذف این ردیف لیست ماهانه بیمه اطمینان دارید؟')) return;

        var token = getAntiForgeryToken();
        fetch('/Contracting/Insurance/' + entryId, {
            method: 'POST',
            headers: {
                'RequestVerificationToken': token
            }
        })
            .then(readJsonSafely)
            .then(function (res) {
                if (res.success) {
                    showNotification(res.message || 'ردیف بیمه با موفقیت حذف شد.', 'success');
                    var row = document.querySelector('#insuranceEntriesBody tr[data-entry-id="' + entryId + '"]');
                    if (row) row.remove();
                    var counter = document.getElementById('insuranceEntriesCount');
                    if (counter) {
                        var current = parseInt(counter.textContent.replace(/[^\d]/g, ''), 10) || 0;
                        counter.textContent = String(Math.max(0, current - 1));
                    }
                    // Refresh credit summary after deletion
                    var cid = getContractId();
                    if (cid) {
                        fetch('/Contracting/CreditSummary/' + cid, {
                            credentials: 'same-origin',
                            headers: { 'X-Requested-With': 'XMLHttpRequest' }
                        })
                            .then(readJsonSafely)
                            .then(function (cs) {
                                if (cs && cs.success && cs.data) {
                                    refreshInsuranceUi({ creditSummary: cs.data });
                                }
                            })
                            .catch(function () { /* silent */ });
                    }
                } else {
                    showNotification(res.message || 'خطا در حذف ردیف بیمه.', 'error');
                }
            })
            .catch(function (err) {
                console.error(err);
                showNotification('خطای ارتباط با سرور در حذف ردیف بیمه.', 'error');
            });
    };

    // ── Clauses & Publication 4311 Importer ─────────────────────────
    window.importStandardClauses = function (contractId) {
        if (!confirm('آیا از بارگذاری ۱۸ ماده استاندارد شرایط عمومی پیمان (نشریه ۴۳۱۱) برای این قرارداد اطمینان دارید؟')) return;

        var token = getAntiForgeryToken();
        showNotification('در حال بارگذاری مواد استاندارد ۴۳۱۱...', 'info');

        fetch('/Contracting/Clauses/ImportStandardTemplate/' + contractId, {
            method: 'POST',
            headers: {
                'RequestVerificationToken': token
            }
        })
            .then(function (res) { return res.json(); })
            .then(function (res) {
                if (res.success) {
                    showNotification(res.message, 'success');
                    setTimeout(function () { window.location.reload(); }, 700);
                } else {
                    showNotification(res.message, 'error');
                }
            })
            .catch(function (err) {
                console.error(err);
                showNotification('خطای شبکه در بارگذاری مواد استاندارد.', 'error');
            });
    };

    window.openNewClauseModal = function () {
        var modal = document.getElementById('newClauseModal');
        if (modal) modal.classList.remove('hidden');
    };

    window.closeClauseModal = function () {
        var modal = document.getElementById('newClauseModal');
        if (modal) modal.classList.add('hidden');
    };

    window.submitClauseForm = function (e) {
        if (e) e.preventDefault();
        var form = document.getElementById('clauseForm');
        if (!form) return;

        var dto = {
            constructionContractId: getContractId(),
            clauseNumber: form.querySelector('[name="ClauseNumber"]')?.value || '',
            title: form.querySelector('[name="Title"]')?.value || '',
            category: form.querySelector('[name="Category"]')?.value || 'General',
            fullText: form.querySelector('[name="FullText"]')?.value || '',
            dueDateShamsi: form.querySelector('[name="DueDateShamsi"]')?.value || ''
        };

        var token = getAntiForgeryToken();
        fetch('/Contracting/Clauses/Save', {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json',
                'RequestVerificationToken': token
            },
            body: JSON.stringify(dto)
        })
            .then(readJsonSafely)
            .then(function (res) {
                if (res.success) {
                    showNotification(res.message, 'success');
                    window.closeClauseModal();
                    setTimeout(function () { window.location.reload(); }, 600);
                } else {
                    showNotification(res.message || 'خطا در ثبت ماده پیمان.', 'error');
                }
            })
            .catch(function (err) {
                console.error(err);
                showNotification('خطای شبکه در ثبت ماده پیمان.', 'error');
            });
    };

    window.deleteClause = function (clauseId) {
        if (!confirm('آیا از حذف این ماده پیمان اطمینان دارید؟')) return;

        var token = getAntiForgeryToken();
        fetch('/Contracting/Clauses/' + clauseId, {
            method: 'POST',
            headers: { 'RequestVerificationToken': token }
        })
            .then(readJsonSafely)
            .then(function (res) {
                if (res.success) {
                    showNotification(res.message, 'success');
                    setTimeout(function () { window.location.reload(); }, 600);
                } else {
                    showNotification(res.message || 'خطا در حذف ماده پیمان.', 'error');
                }
            })
            .catch(function (err) {
                console.error(err);
                showNotification('خطای شبکه در حذف ماده پیمان.', 'error');
            });
    };

    window.filterClausesByCategory = function (category) {
        var cards = document.querySelectorAll('.clause-card');
        cards.forEach(function (card) {
            var cardCat = card.getAttribute('data-category');
            if (!category || category === 'all' || cardCat === category) {
                card.classList.remove('hidden');
            } else {
                card.classList.add('hidden');
            }
        });

        // Filter button styles
        document.querySelectorAll('.clause-filter-btn').forEach(function (btn) {
            if (btn.getAttribute('data-filter') === category) {
                btn.classList.add('bg-blue-600', 'text-white');
                btn.classList.remove('bg-slate-100', 'text-slate-700', 'dark:bg-slate-800', 'dark:text-slate-300');
            } else {
                btn.classList.remove('bg-blue-600', 'text-white');
                btn.classList.add('bg-slate-100', 'text-slate-700', 'dark:bg-slate-800', 'dark:text-slate-300');
            }
        });
    };

    // ── Amendments & Real-Time Financial Impact ─────────────────────
    window.openNewAmendmentModal = function () {
        var modal = document.getElementById('newAmendmentModal');
        if (modal) modal.classList.remove('hidden');
    };

    window.closeAmendmentModal = function () {
        var modal = document.getElementById('newAmendmentModal');
        if (modal) modal.classList.add('hidden');
    };

    window.submitAmendmentForm = function (e) {
        if (e) e.preventDefault();
        var form = document.getElementById('amendmentForm');
        if (!form) return;

        var formData = new FormData(form);
        var token = getAntiForgeryToken();

        fetch('/Contracting/Amendments/Save', {
            method: 'POST',
            headers: { 'RequestVerificationToken': token },
            body: formData
        })
            .then(readJsonSafely)
            .then(function (res) {
                if (res.success) {
                    showNotification(res.message, 'success');
                    window.closeAmendmentModal();
                    setTimeout(function () { window.location.reload(); }, 600);
                } else {
                    showNotification(res.message || 'خطا در ثبت الحاقیه.', 'error');
                }
            })
            .catch(function (err) {
                console.error(err);
                showNotification('خطای شبکه در ثبت الحاقیه.', 'error');
            });
    };

    window.deleteAmendment = function (amendmentId) {
        if (!confirm('آیا از حذف این الحاقیه اطمینان دارید؟ مبالغ مؤثر و سقف بیمه مجدداً محاسبه خواهند شد.')) return;

        var token = getAntiForgeryToken();
        fetch('/Contracting/Amendments/' + amendmentId, {
            method: 'POST',
            headers: { 'RequestVerificationToken': token }
        })
            .then(readJsonSafely)
            .then(function (res) {
                if (res.success) {
                    showNotification(res.message, 'success');
                    setTimeout(function () { window.location.reload(); }, 600);
                } else {
                    showNotification(res.message || 'خطا در حذف الحاقیه.', 'error');
                }
            })
            .catch(function (err) {
                console.error(err);
                showNotification('خطای شبکه در حذف الحاقیه.', 'error');
            });
    };

    // ── Guarantees & Clearance ──────────────────────────────────────
    window.openNewGuaranteeModal = function () {
        var modal = document.getElementById('newGuaranteeModal');
        if (modal) modal.classList.remove('hidden');
    };

    window.closeGuaranteeModal = function () {
        var modal = document.getElementById('newGuaranteeModal');
        if (modal) modal.classList.add('hidden');
    };

    window.submitGuaranteeForm = function (e) {
        if (e) e.preventDefault();
        var form = document.getElementById('guaranteeForm');
        if (!form) return;

        var formData = new FormData(form);
        var token = getAntiForgeryToken();

        fetch('/Contracting/Guarantees/Save', {
            method: 'POST',
            headers: { 'RequestVerificationToken': token },
            body: formData
        })
            .then(readJsonSafely)
            .then(function (res) {
                if (res.success) {
                    showNotification(res.message, 'success');
                    window.closeGuaranteeModal();
                    setTimeout(function () { window.location.reload(); }, 600);
                } else {
                    showNotification(res.message || 'خطا در ثبت ضمانت‌نامه.', 'error');
                }
            })
            .catch(function (err) {
                console.error(err);
                showNotification('خطای شبکه در ثبت ضمانت‌نامه.', 'error');
            });
    };

    window.deleteGuarantee = function (guaranteeId) {
        if (!confirm('آیا از حذف این ضمانت‌نامه اطمینان دارید؟')) return;

        var token = getAntiForgeryToken();
        fetch('/Contracting/Guarantees/' + guaranteeId, {
            method: 'POST',
            headers: { 'RequestVerificationToken': token }
        })
            .then(readJsonSafely)
            .then(function (res) {
                if (res.success) {
                    showNotification(res.message, 'success');
                    setTimeout(function () { window.location.reload(); }, 600);
                } else {
                    showNotification(res.message || 'خطا در حذف ضمانت‌نامه.', 'error');
                }
            })
            .catch(function (err) {
                console.error(err);
                showNotification('خطای شبکه در حذف ضمانت‌نامه.', 'error');
            });
    };

    // ── Rahkaran Statements & Sync ──────────────────────────────────
    window.syncRahkaranStatements = function (contractId) {
        var btn = document.getElementById('syncRahkaranBtn');
        var originalHtml = btn ? btn.innerHTML : '';
        if (btn) {
            btn.disabled = true;
            btn.innerHTML = '<i class="bi bi-arrow-repeat animate-spin"></i><span>در حال همگام‌سازی از راهکاران...</span>';
        }

        var token = getAntiForgeryToken();
        fetch('/Contracting/Statements/SyncRahkaran/' + contractId, {
            method: 'POST',
            headers: { 'RequestVerificationToken': token }
        })
            .then(readJsonSafely)
            .then(function (res) {
                if (btn) {
                    btn.disabled = false;
                    btn.innerHTML = originalHtml;
                }
                if (res.success) {
                    showNotification(res.message, 'success');
                    setTimeout(function () { window.location.reload(); }, 800);
                } else {
                    showNotification(res.message, 'error');
                }
            })
            .catch(function (err) {
                console.error(err);
                if (btn) {
                    btn.disabled = false;
                    btn.innerHTML = originalHtml;
                }
                showNotification('خطای شبکه در همگام‌سازی با راهکاران.', 'error');
            });
    };

    window.openNewStatementModal = function () {
        var modal = document.getElementById('newStatementModal');
        if (modal) modal.classList.remove('hidden');
    };

    window.closeStatementModal = function () {
        var modal = document.getElementById('newStatementModal');
        if (modal) modal.classList.add('hidden');
    };

    window.submitStatementForm = function (e) {
        if (e) e.preventDefault();
        var form = document.getElementById('statementForm');
        if (!form) return;

        var dto = {
            constructionContractId: getContractId(),
            statementNumber: form.querySelector('[name="StatementNumber"]')?.value || '',
            statementDateShamsi: form.querySelector('[name="StatementDateShamsi"]')?.value || '',
            grossAmount: cleanNumber(form.querySelector('[name="GrossAmount"]')?.value),
            approvedAmount: cleanNumber(form.querySelector('[name="ApprovedAmount"]')?.value),
            netPayableAmount: cleanNumber(form.querySelector('[name="NetPayableAmount"]')?.value),
            rahkaranVoucherNumber: form.querySelector('[name="RahkaranVoucherNumber"]')?.value || ''
        };

        var token = getAntiForgeryToken();
        fetch('/Contracting/Statements/SaveManual', {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json',
                'RequestVerificationToken': token
            },
            body: JSON.stringify(dto)
        })
            .then(readJsonSafely)
            .then(function (res) {
                if (res.success) {
                    showNotification(res.message, 'success');
                    window.closeStatementModal();
                    setTimeout(function () { window.location.reload(); }, 600);
                } else {
                    showNotification(res.message || 'خطا در ثبت صورت‌وضعیت.', 'error');
                }
            })
            .catch(function (err) {
                console.error(err);
                showNotification('خطای شبکه در ثبت صورت‌وضعیت.', 'error');
            });
    };

    window.deleteStatement = function (statementId) {
        if (!confirm('آیا از حذف این صورت‌وضعیت اطمینان دارید؟')) return;

        var token = getAntiForgeryToken();
        fetch('/Contracting/Statements/' + statementId, {
            method: 'POST',
            headers: { 'RequestVerificationToken': token }
        })
            .then(readJsonSafely)
            .then(function (res) {
                if (res.success) {
                    showNotification(res.message, 'success');
                    setTimeout(function () { window.location.reload(); }, 600);
                } else {
                    showNotification(res.message || 'خطا در حذف صورت‌وضعیت.', 'error');
                }
            })
            .catch(function (err) {
                console.error(err);
                showNotification('خطای شبکه در حذف صورت‌وضعیت.', 'error');
            });
    };

    // ── Smart Alert Engine & Recipients Management ──────────────────
    window.triggerAlertEvaluation = function (contractId) {
        var token = getAntiForgeryToken();
        showNotification('در حال بررسی و ارزیابی هشدارهای چندکاناله...', 'info');

        fetch('/Contracting/Alerts/TriggerNow/' + contractId, {
            method: 'POST',
            headers: { 'RequestVerificationToken': token }
        })
            .then(readJsonSafely)
            .then(function (res) {
                if (res.success) {
                    showNotification(res.message, 'success');
                    setTimeout(function () { window.location.reload(); }, 1000);
                } else {
                    showNotification(res.message || 'خطا در ارزیابی هشدارها.', 'error');
                }
            })
            .catch(function (err) {
                console.error(err);
                showNotification('خطای شبکه در ارزیابی فوری هشدارها.', 'error');
            });
    };

    window.openNewAlertSubModal = function () {
        var modal = document.getElementById('newAlertSubModal');
        if (modal) modal.classList.remove('hidden');
    };

    window.closeAlertSubModal = function () {
        var modal = document.getElementById('newAlertSubModal');
        if (modal) modal.classList.add('hidden');
    };

    function setupUserAutocomplete() {
        var searchInput = document.getElementById('alertUserSearchInput');
        var resultsBox = document.getElementById('alertUserSearchResults');
        var selectedUserId = document.getElementById('alertRecipientUserId');
        var nameInput = document.getElementById('alertRecipientName');
        var mobileInput = document.getElementById('alertRecipientMobile');

        if (!searchInput || !resultsBox) return;

        var userLookupTimeout = null;
        searchInput.addEventListener('input', function () {
            var val = searchInput.value.trim();
            if (userLookupTimeout) clearTimeout(userLookupTimeout);

            if (!val || val.length < 2) {
                resultsBox.classList.add('hidden');
                resultsBox.innerHTML = '';
                return;
            }

            userLookupTimeout = setTimeout(function () {
                fetch('/Contracting/UsersLookup?term=' + encodeURIComponent(val), {
                    credentials: 'same-origin',
                    headers: { 'X-Requested-With': 'XMLHttpRequest' }
                })
                    .then(readJsonSafely)
                    .then(function (res) {
                        if (!res || !res.success || !res.data || res.data.length === 0) {
                            resultsBox.innerHTML = '<div class="p-2 text-xs text-slate-400 text-center">کاربری یافت نشد</div>';
                            resultsBox.classList.remove('hidden');
                            return;
                        }

                        resultsBox.innerHTML = '';
                        res.data.forEach(function (user) {
                            var item = document.createElement('div');
                            item.className = 'p-2 hover:bg-slate-100 dark:hover:bg-slate-700 cursor-pointer text-xs flex justify-between items-center border-b border-slate-100 dark:border-slate-700/50';
                            item.innerHTML = '<div><div class="font-bold text-slate-900 dark:text-white">' + user.fullName + '</div><div class="text-[10px] text-slate-400">' + (user.department || 'بدون دپارتمان') + '</div></div><span class="font-mono text-[11px] text-slate-500">' + (user.phoneNumber || '-') + '</span>';

                            item.addEventListener('click', function () {
                                if (selectedUserId) selectedUserId.value = user.id;
                                if (nameInput) nameInput.value = user.fullName;
                                if (mobileInput && user.phoneNumber) mobileInput.value = user.phoneNumber;
                                searchInput.value = user.fullName;
                                resultsBox.classList.add('hidden');
                            });

                            resultsBox.appendChild(item);
                        });
                        resultsBox.classList.remove('hidden');
                    })
                    .catch(function (err) {
                        console.error('User lookup error:', err);
                    });
            }, 300);
        });

        document.addEventListener('click', function (e) {
            if (!searchInput.contains(e.target) && !resultsBox.contains(e.target)) {
                resultsBox.classList.add('hidden');
            }
        });
    }

    window.submitAlertSubForm = function (e) {
        if (e) e.preventDefault();
        var form = document.getElementById('alertSubForm');
        if (!form) return;

        var isSms = form.querySelector('#alertSubSms')?.checked || false;
        var isInApp = form.querySelector('#alertSubInApp')?.checked || false;
        var channel = (isSms && isInApp) ? 3 : (isSms ? 2 : (isInApp ? 1 : 1));

        var dto = {
            constructionContractId: getContractId(),
            userId: form.querySelector('#alertRecipientUserId')?.value || null,
            recipientFullName: form.querySelector('#alertRecipientName')?.value || '',
            mobileNumber: form.querySelector('#alertRecipientMobile')?.value || '',
            channel: channel
        };

        var token = getAntiForgeryToken();
        fetch('/Contracting/Alerts/SaveSubscription', {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json',
                'RequestVerificationToken': token
            },
            body: JSON.stringify(dto)
        })
            .then(readJsonSafely)
            .then(function (res) {
                if (res.success) {
                    showNotification(res.message, 'success');
                    window.closeAlertSubModal();
                    setTimeout(function () { window.location.reload(); }, 600);
                } else {
                    showNotification(res.message || 'خطا در ثبت اشتراک هشدار.', 'error');
                }
            })
            .catch(function (err) {
                console.error(err);
                showNotification('خطای شبکه در ثبت اشتراک هشدار.', 'error');
            });
    };

    window.deleteAlertSub = function (subId) {
        if (!confirm('آیا از حذف این دریافت‌کننده هشدار اطمینان دارید؟')) return;

        var token = getAntiForgeryToken();
        fetch('/Contracting/Alerts/Subscription/' + subId, {
            method: 'POST',
            headers: { 'RequestVerificationToken': token }
        })
            .then(readJsonSafely)
            .then(function (res) {
                if (res.success) {
                    showNotification(res.message, 'success');
                    setTimeout(function () { window.location.reload(); }, 600);
                } else {
                    showNotification(res.message || 'خطا در حذف اشتراک هشدار.', 'error');
                }
            })
            .catch(function (err) {
                console.error(err);
                showNotification('خطای شبکه در حذف اشتراک هشدار.', 'error');
            });
    };

    // ── Excel Export (real file download, no stuck tab) ─────────────
    function initExcelExport() {
        var link = document.getElementById('btnExportInsuranceCardex');
        if (!link) return;

        link.addEventListener('click', function (e) {
            // Let the browser handle it natively when downloads are not intercepted
            // (plain anchor with download attr). We only take over to guarantee a
            // clean blob download + error toast when something fails server-side.
            if (link.dataset.exportBusy === '1') {
                e.preventDefault();
                return;
            }

            e.preventDefault();
            e.stopPropagation();

            var url = link.getAttribute('href');
            if (!url) return;

            var label = link.querySelector('.export-label');
            var originalText = label ? label.textContent : '';
            link.dataset.exportBusy = '1';
            link.classList.add('is-loading');
            link.setAttribute('aria-busy', 'true');
            if (label) label.textContent = 'در حال آماده‌سازی...';

            function reset() {
                link.dataset.exportBusy = '0';
                link.classList.remove('is-loading');
                link.removeAttribute('aria-busy');
                if (label) label.textContent = originalText || 'خروجی اکسل';
            }

            fetch(url, {
                method: 'GET',
                credentials: 'same-origin',
                headers: { 'X-Requested-With': 'XMLHttpRequest' }
            })
                .then(function (res) {
                    var contentType = (res.headers.get('Content-Type') || '').toLowerCase();

                    if (!res.ok) {
                        // Server returned JSON error (or HTML error page)
                        if (contentType.indexOf('application/json') >= 0) {
                            return res.json().then(function (data) {
                                throw new Error((data && data.message) || 'خطا در تولید فایل اکسل.');
                            });
                        }
                        throw new Error('خطا در تولید فایل اکسل (کد ' + res.status + ').');
                    }

                    // Guard: if the server accidentally returned HTML/JSON instead of
                    // a spreadsheet, do NOT save a corrupt .xlsx — surface a toast.
                    if (contentType.indexOf('spreadsheetml') < 0 && contentType.indexOf('octet-stream') < 0) {
                        if (contentType.indexOf('application/json') >= 0) {
                            return res.json().then(function (data) {
                                throw new Error((data && data.message) || 'پاسخ سرور فایل اکسل نبود.');
                            });
                        }
                        throw new Error('پاسخ سرور فایل اکسل معتبر نبود.');
                    }

                    var disposition = res.headers.get('Content-Disposition') || '';
                    var match = /filename\*=UTF-8''([^;]+)|filename="?([^";]+)"?/i.exec(disposition);
                    var fileName = 'InsuranceCardex.xlsx';
                    if (match) {
                        fileName = decodeURIComponent(match[1] || match[2] || fileName);
                    }

                    return res.blob().then(function (blob) {
                        if (!blob || blob.size === 0) {
                            throw new Error('فایل اکسل خالی است.');
                        }
                        var objectUrl = URL.createObjectURL(blob);
                        var a = document.createElement('a');
                        a.href = objectUrl;
                        a.download = fileName;
                        a.rel = 'noopener';
                        document.body.appendChild(a);
                        a.click();
                        document.body.removeChild(a);
                        setTimeout(function () { URL.revokeObjectURL(objectUrl); }, 1500);
                        showNotification('فایل اکسل کاردکس با موفقیت دانلود شد.', 'success');
                    });
                })
                .catch(function (err) {
                    console.error('[ExportInsuranceCardex]', err);
                    showNotification((err && err.message) || 'خطا در خروجی اکسل. لطفاً دوباره تلاش کنید.', 'error');
                })
                .finally(reset);
        });
    }

    // ── Document Initialization ─────────────────────────────────────
    document.addEventListener('DOMContentLoaded', function () {
        initTabs();
        setupInsuranceOverrunGuard();
        setupUserAutocomplete();
        initExcelExport();
    });

})();
