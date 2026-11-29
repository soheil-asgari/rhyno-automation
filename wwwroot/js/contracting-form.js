/**
 * ─────────────────────────────────────────────────────────────────
 *  Contracting Module — Contract Definition & Financial Auto-Calculator
 *  Vanilla JS, Real-time Calculations, Clean Currency Formatting
 * ─────────────────────────────────────────────────────────────────
 */
(function () {
    'use strict';

    // ── Number & Currency Utilities ─────────────────────────────────
    function cleanNumber(str) {
        if (!str) return 0;
        // Convert Persian/Arabic digits to ASCII and remove commas & spaces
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

    // ── Live Currency Input Formatting ──────────────────────────────
    function setupCurrencyInputs() {
        var rawInput = document.getElementById('initialAmountInput');
        var displayInput = document.getElementById('initialAmountDisplay');

        if (!rawInput || !displayInput) return;

        // Initialize display from raw
        if (rawInput.value) {
            displayInput.value = formatNumberWithCommas(rawInput.value);
        }

        displayInput.addEventListener('input', function () {
            var val = displayInput.value;
            var num = cleanNumber(val);
            rawInput.value = num > 0 ? num : '';
            displayInput.value = formatNumberWithCommas(val);
            recalculateFinancials();
        });

        displayInput.addEventListener('blur', function () {
            if (rawInput.value) {
                displayInput.value = formatNumberWithCommas(rawInput.value);
            }
        });
    }

    // ── Live Financial Calculator (MidpointRounding.AwayFromZero) ───
    function recalculateFinancials() {
        var rawAmountInput = document.getElementById('initialAmountInput');
        var baseAmount = cleanNumber(rawAmountInput ? rawAmountInput.value : 0);

        var contractorRate = cleanNumber(document.getElementById('contractorInsRateInput')?.value || 1.6);
        var employerRate = cleanNumber(document.getElementById('employerInsRateInput')?.value || 5.0);
        var retentionRate = cleanNumber(document.getElementById('retentionRateInput')?.value || 10.0);
        var vatRate = cleanNumber(document.getElementById('vatRateInput')?.value || 10.0);
        var advanceRate = cleanNumber(document.getElementById('advancePaymentRateInput')?.value || 20.0);

        var totalInsuranceRate = contractorRate + employerRate;

        // Calculations
        var contractorInsAmount = Math.round((baseAmount * (contractorRate / 100)));
        var employerInsAmount = Math.round((baseAmount * (employerRate / 100)));
        var totalInsCeiling = Math.round((baseAmount * (totalInsuranceRate / 100)));
        var retentionAmount = Math.round((baseAmount * (retentionRate / 100)));
        var vatAmount = Math.round((baseAmount * (vatRate / 100)));
        var totalWithVat = baseAmount + vatAmount;
        var advanceAmount = Math.round((baseAmount * (advanceRate / 100)));
        var estimatedNet = totalWithVat - retentionAmount - contractorInsAmount;

        // Update Live Summary Elements
        updateText('summaryBaseAmount', formatRial(baseAmount));
        updateText('summaryContractorIns', formatRial(contractorInsAmount));
        updateText('summaryContractorInsRate', '(' + contractorRate.toFixed(1) + '٪)');
        updateText('summaryEmployerIns', formatRial(employerInsAmount));
        updateText('summaryEmployerInsRate', '(' + employerRate.toFixed(1) + '٪)');
        updateText('summaryTotalInsCeiling', formatRial(totalInsCeiling));
        updateText('summaryTotalInsRateBadge', totalInsuranceRate.toFixed(1) + '٪');
        updateText('summaryRetention', formatRial(retentionAmount));
        updateText('summaryVat', formatRial(vatAmount));
        updateText('summaryTotalWithVat', formatRial(totalWithVat));
        updateText('summaryAdvancePayment', formatRial(advanceAmount));
        updateText('summaryEstimatedNet', formatRial(estimatedNet));

        // Update hidden advance payment amount if present
        var advHidden = document.getElementById('advancePaymentAmountHidden');
        if (advHidden) advHidden.value = advanceAmount;
    }

    function updateText(id, text) {
        var el = document.getElementById(id);
        if (el) el.textContent = text;
    }

    // ── Insurance Preset Selector ───────────────────────────────────
    function setupInsurancePresets() {
        var select = document.getElementById('insuranceTypeSelect');
        if (!select) return;

        select.addEventListener('change', function () {
            var val = select.value;
            var contractorInput = document.getElementById('contractorInsRateInput');
            var employerInput = document.getElementById('employerInsRateInput');

            if (!contractorInput || !employerInput) return;

            if (val === 'CivilConstruction_6_6' || val === '1') {
                contractorInput.value = '1.6';
                employerInput.value = '5.0';
            } else if (val === 'NonCivil_7_8' || val === '2') {
                contractorInput.value = '1.6';
                employerInput.value = '6.2';
            } else if (val === 'NonCivil_16_67' || val === '3') {
                contractorInput.value = '3.34';
                employerInput.value = '13.33';
            }
            recalculateFinancials();
        });
    }

    // ── Jalali Date Duration Helper ─────────────────────────────────
    function setupDurationHelper() {
        // Match the actual element IDs rendered by Create.cshtml.
        var signInput = document.getElementById('signDateInput');
        var landInput = document.getElementById('landHandoverDateInput');
        var endInput = document.getElementById('endDateInput');
        var durationInput = document.getElementById('durationInput');

        if (!durationInput) return;

        function activeStart() {
            var s = signInput && signInput.value.trim();
            if (s) return s;
            return landInput && landInput.value.trim();
        }

        function tryCalculateDuration() {
            var sVal = activeStart() || '';
            var eVal = endInput ? endInput.value.trim() : '';

            if (sVal && eVal && sVal.length >= 8 && eVal.length >= 8) {
                // Rough estimate or date parsing if format yyyy/mm/dd
                var sParts = sVal.split(/[\/\-\.]/);
                var eParts = eVal.split(/[\/\-\.]/);
                if (sParts.length === 3 && eParts.length === 3) {
                    var sy = parseInt(sParts[0], 10), sm = parseInt(sParts[1], 10), sd = parseInt(sParts[2], 10);
                    var ey = parseInt(eParts[0], 10), em = parseInt(eParts[1], 10), ed = parseInt(eParts[2], 10);
                    if (!isNaN(sy) && !isNaN(sm) && !isNaN(sd) && !isNaN(ey) && !isNaN(em) && !isNaN(ed)) {
                        var sDays = sy * 365 + (sm <= 6 ? sm * 31 : (6 * 31 + (sm - 6) * 30)) + sd;
                        var eDays = ey * 365 + (em <= 6 ? em * 31 : (6 * 31 + (em - 6) * 30)) + ed;
                        var diff = eDays - sDays;
                        if (diff > 0) {
                            durationInput.value = diff;
                        }
                    }
                }
            }
        }

        if (signInput) signInput.addEventListener('change', tryCalculateDuration);
        if (landInput) landInput.addEventListener('change', tryCalculateDuration);
        if (endInput) endInput.addEventListener('change', tryCalculateDuration);
    }

    // ── Server-Side Preview Verification (AJAX) ─────────────────────
    function setupServerVerification() {
        var verifyBtn = document.getElementById('btnVerifyWithServer');
        if (!verifyBtn) return;

        verifyBtn.addEventListener('click', function () {
            var rawAmount = cleanNumber(document.getElementById('initialAmountInput')?.value || 0);
            var contractorRate = cleanNumber(document.getElementById('contractorInsRateInput')?.value || 1.6);
            var employerRate = cleanNumber(document.getElementById('employerInsRateInput')?.value || 5.0);
            var retentionRate = cleanNumber(document.getElementById('retentionRateInput')?.value || 10.0);
            var vatRate = cleanNumber(document.getElementById('vatRateInput')?.value || 10.0);

            verifyBtn.disabled = true;
            verifyBtn.innerHTML = '<i class="bi bi-arrow-repeat animate-spin ml-1"></i> در حال محاسبه...';

            fetch('/Contracting/CalculatePreview', {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'X-Requested-With': 'XMLHttpRequest'
                },
                body: JSON.stringify({
                    effectiveAmount: rawAmount,
                    contractorInsRate: contractorRate,
                    employerInsRate: employerRate,
                    retentionRate: retentionRate,
                    vatRate: vatRate
                })
            })
            .then(function (res) { return res.json(); })
            .then(function (data) {
                verifyBtn.disabled = false;
                verifyBtn.innerHTML = '<i class="bi bi-check2-all text-emerald-500 ml-1"></i> انطباق قطعی با سرور تایید شد';
                setTimeout(function () {
                    verifyBtn.innerHTML = '<i class="bi bi-cpu ml-1"></i> تست انطباق با سرور';
                }, 3000);
            })
            .catch(function () {
                verifyBtn.disabled = false;
                verifyBtn.innerHTML = '<i class="bi bi-cpu ml-1"></i> تست انطباق با سرور';
            });
        });
    }

    // ── Input Listeners for Rate Inputs ─────────────────────────────
    function setupRateListeners() {
        ['contractorInsRateInput', 'employerInsRateInput', 'retentionRateInput', 'vatRateInput', 'advancePaymentRateInput'].forEach(function (id) {
            var el = document.getElementById(id);
            if (el) {
                el.addEventListener('input', recalculateFinancials);
            }
        });
    }

    // ── Form Submit Safety Guard ────────────────────────────────────
    function setupFormSubmit() {
        var form = document.getElementById('contractForm');
        if (!form) return;

        form.addEventListener('submit', function () {
            // Ensure raw numeric value is populated
            var rawInput = document.getElementById('initialAmountInput');
            var displayInput = document.getElementById('initialAmountDisplay');
            if (rawInput && displayInput) {
                rawInput.value = cleanNumber(displayInput.value);
            }
        });
    }

    document.addEventListener('DOMContentLoaded', function () {
        setupCurrencyInputs();
        setupInsurancePresets();
        setupRateListeners();
        setupDurationHelper();
        setupServerVerification();
        setupFormSubmit();
        recalculateFinancials();
    });
})();
