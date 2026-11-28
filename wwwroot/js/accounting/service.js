/**
 * Rhyno ERP — Accounting API service layer.
 *
 * Thin, swappable wrapper over the existing `/api/vouchers/*` endpoints.
 * Every method returns a Promise and normalises error messages so the UI
 * never has to know about HTTP details.
 *
 * Backend contract (see Controllers/Financial/VouchersController.cs):
 *   GET  /api/vouchers/defaults        -> { issuer, todayJalali, nextDailyNo, documentNo }
 *   GET  /api/vouchers/journal-types   -> [{ id, name, code }]
 *   GET  /api/vouchers/subsidiaries?q= -> [{ id, code, name, generalCode, generalName, groupCode, groupName, nature }]
 *   GET  /api/vouchers/floating-details?subsidiaryId=&q= -> [{ id, code, name, type }]
 *   GET  /api/vouchers/{id}            -> full document incl. lines + hierarchy
 *   POST /api/vouchers/save            -> { id, voucherNo, message }   (create)
 *   PUT  /api/vouchers/{id}            -> { id, voucherNo, message }   (update in place)
 */
(function (root) {
    'use strict';

    function getAntiForgeryToken() {
        var meta = document.querySelector('meta[name="request-verification-token"]');
        if (meta) return meta.content;
        var form = document.getElementById('rhGlobalAntiForgery');
        if (form) {
            var input = form.querySelector('input[name="__RequestVerificationToken"]');
            if (input) return input.value;
        }
        return '';
    }

    function request(url, options) {
        options = options || {};
        var headers = Object.assign({ 'Accept': 'application/json' }, options.headers || {});
        if (options.method && options.method !== 'GET') {
            var token = getAntiForgeryToken();
            if (token) headers['RequestVerificationToken'] = token;
            if (options.body) headers['Content-Type'] = 'application/json';
        }
        return fetch(url, {
            method: options.method || 'GET',
            headers: headers,
            body: options.body,
            credentials: 'same-origin'
        }).then(function (res) {
            return res.json().catch(function () { return {}; }).then(function (data) {
                if (!res.ok) {
                    var msg = data && (data.message || data.detail || data.title);
                    throw new Error(msg || ('خطای سرور (' + res.status + ')'));
                }
                return data;
            });
        });
    }

    var Service = {
        getDefaults: function () {
            return request('/api/vouchers/defaults');
        },
        getJournalTypes: function () {
            return request('/api/vouchers/journal-types');
        },
        searchAccounts: function (query) {
            var url = '/api/vouchers/subsidiaries';
            if (query) url += '?q=' + encodeURIComponent(query);
            return request(url);
        },
        searchFloatingDetails: function (subsidiaryId, query) {
            var params = new URLSearchParams();
            if (subsidiaryId) params.append('subsidiaryId', subsidiaryId);
            if (query) params.append('q', query);
            return request('/api/vouchers/floating-details?' + params.toString());
        },
        getDocument: function (id) {
            return request('/api/vouchers/' + encodeURIComponent(id));
        },
        saveDocument: function (payload) {
            return request('/api/vouchers/save', {
                method: 'POST',
                body: JSON.stringify(payload)
            });
        },
        updateDocument: function (id, payload) {
            return request('/api/vouchers/' + encodeURIComponent(id), {
                method: 'PUT',
                body: JSON.stringify(payload)
            });
        }
    };

    root.RhynoAccounting = root.RhynoAccounting || {};
    root.RhynoAccounting.Service = Service;
})(typeof window !== 'undefined' ? window : globalThis);
