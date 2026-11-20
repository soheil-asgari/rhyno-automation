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

        function activateTab(targetId) {
            tabButtons.forEach(function (btn) {
                var btnTarget = btn.getAttribute('data-target');
                if (btnTarget === targetId) {
                    btn.classList.add('font-bold', 'text-blue-600', 'dark:text-blue-400', 'border-blue-600', 'dark:border-blue-400');
                    btn.classList.remove('text-slate-500', 'dark:text-slate-400', 'border-transparent');
                } else {
                    btn.classList.remove('font-bold', 'text-blue-600', 'dark:text-blue-400', 'border-blue-600', 'dark:border-blue-400');
                    btn.classList.add('text-slate-500', 'dark:text-slate-400', 'border-transparent');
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
                    .then(function (res) { return res.json(); })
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

        var formData = new FormData(form);
        var token = getAntiForgeryToken();

        fetch('/Contracting/Insurance/Save', {
            method: 'POST',
            headers: {
                'RequestVerificationToken': token
            },
            body: formData
        })
            .then(function (res) { return res.json(); })
            .then(function (res) {
                if (res.success) {
                    showNotification(res.message || 'ردیف بیمه با موفقیت ثبت شد.', 'success');
                    window.closeInsuranceModal();
                    setTimeout(function () { window.location.reload(); }, 600);
                } else if (res.requiresAcknowledgment) {
                    if (res.canAcknowledge) {
                        var ack = confirm(res.message + '\nآیا مایل به تایید و ثبت با وجود مازاد سقف بیمه هستید؟');
                        if (ack) {
                            formData.set('IsOverrunAcknowledged', 'true');
                            fetch('/Contracting/Insurance/Save', {
                                method: 'POST',
                                headers: { 'RequestVerificationToken': token },
                                body: formData
                            })
                                .then(function (r) { return r.json(); })
                                .then(function (r2) {
                                    if (r2.success) {
                                        showNotification('ردیف بیمه با تایید مازاد سقف ثبت شد.', 'success');
                                        window.closeInsuranceModal();
                                        setTimeout(function () { window.location.reload(); }, 600);
                                    } else {
                                        showNotification(r2.message, 'error');
                                    }
                                });
                        }
                    } else {
                        showNotification(res.message, 'error');
                    }
                } else {
                    showNotification(res.message || 'خطا در ثبت ردیف بیمه.', 'error');
                }
            })
            .catch(function (err) {
                console.error(err);
                showNotification('خطای شبکه در ثبت ردیف بیمه.', 'error');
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
            .then(function (res) { return res.json(); })
            .then(function (res) {
                if (res.success) {
                    showNotification(res.message || 'ردیف بیمه با موفقیت حذف شد.', 'success');
                    setTimeout(function () { window.location.reload(); }, 600);
                } else {
                    showNotification(res.message, 'error');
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
            .then(function (res) { return res.json(); })
            .then(function (res) {
                if (res.success) {
                    showNotification(res.message, 'success');
                    window.closeClauseModal();
                    setTimeout(function () { window.location.reload(); }, 600);
                } else {
                    showNotification(res.message, 'error');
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
            .then(function (res) { return res.json(); })
            .then(function (res) {
                if (res.success) {
                    showNotification(res.message, 'success');
                    setTimeout(function () { window.location.reload(); }, 600);
                } else {
                    showNotification(res.message, 'error');
                }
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
            .then(function (res) { return res.json(); })
            .then(function (res) {
                if (res.success) {
                    showNotification(res.message, 'success');
                    window.closeAmendmentModal();
                    setTimeout(function () { window.location.reload(); }, 600);
                } else {
                    showNotification(res.message, 'error');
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
            .then(function (res) { return res.json(); })
            .then(function (res) {
                if (res.success) {
                    showNotification(res.message, 'success');
                    setTimeout(function () { window.location.reload(); }, 600);
                } else {
                    showNotification(res.message, 'error');
                }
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
            .then(function (res) { return res.json(); })
            .then(function (res) {
                if (res.success) {
                    showNotification(res.message, 'success');
                    window.closeGuaranteeModal();
                    setTimeout(function () { window.location.reload(); }, 600);
                } else {
                    showNotification(res.message, 'error');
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
            .then(function (res) { return res.json(); })
            .then(function (res) {
                if (res.success) {
                    showNotification(res.message, 'success');
                    setTimeout(function () { window.location.reload(); }, 600);
                } else {
                    showNotification(res.message, 'error');
                }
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
            .then(function (res) { return res.json(); })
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
            .then(function (res) { return res.json(); })
            .then(function (res) {
                if (res.success) {
                    showNotification(res.message, 'success');
                    window.closeStatementModal();
                    setTimeout(function () { window.location.reload(); }, 600);
                } else {
                    showNotification(res.message, 'error');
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
            .then(function (res) { return res.json(); })
            .then(function (res) {
                if (res.success) {
                    showNotification(res.message, 'success');
                    setTimeout(function () { window.location.reload(); }, 600);
                } else {
                    showNotification(res.message, 'error');
                }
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
            .then(function (res) { return res.json(); })
            .then(function (res) {
                if (res.success) {
                    showNotification(res.message, 'success');
                    setTimeout(function () { window.location.reload(); }, 1000);
                } else {
                    showNotification(res.message, 'error');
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
                fetch('/Contracting/UsersLookup?term=' + encodeURIComponent(val))
                    .then(function (r) { return r.json(); })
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
            .then(function (res) { return res.json(); })
            .then(function (res) {
                if (res.success) {
                    showNotification(res.message, 'success');
                    window.closeAlertSubModal();
                    setTimeout(function () { window.location.reload(); }, 600);
                } else {
                    showNotification(res.message, 'error');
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
            .then(function (res) { return res.json(); })
            .then(function (res) {
                if (res.success) {
                    showNotification(res.message, 'success');
                    setTimeout(function () { window.location.reload(); }, 600);
                } else {
                    showNotification(res.message, 'error');
                }
            });
    };

    // ── Document Initialization ─────────────────────────────────────
    document.addEventListener('DOMContentLoaded', function () {
        initTabs();
        setupInsuranceOverrunGuard();
        setupUserAutocomplete();
    });

})();
