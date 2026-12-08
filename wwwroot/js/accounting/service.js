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
 *   GET  /api/vouchers/fiscal-years    -> [{ id, name, startDate, endDate }]
 *   GET  /api/vouchers/subsidiaries?q= -> [{ id, code, name, generalCode, generalName, groupCode, groupName, nature }]
 *   GET  /api/vouchers/account-tree?q= -> full ordered account list (same shape as subsidiaries)
 *   GET  /api/vouchers/floating-details?subsidiaryId=&q= -> [{ id, code, name, type }]
 *   GET  /api/vouchers/{id}            -> full document incl. lines + hierarchy
 *   GET  /api/vouchers/{id}/attachments / POST (upload)
 *   POST /api/vouchers/save            -> { id, voucherNo, message }   (create)
 *   PUT  /api/vouchers/{id}            -> { id, voucherNo, message }   (update in place)
 *   POST /api/vouchers/{id}/post|copy|reverse|void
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

    function parseResponse(res) {
        return res.text().then(function (text) {
            var data = {};
            if (text) {
                try { data = JSON.parse(text); } catch (e) { data = { message: text }; }
            }
            if (!res.ok) {
                var msg = data && (data.message || data.detail || data.title);
                throw new Error(msg || ('خطای سرور (' + res.status + ')'));
            }
            return data;
        });
    }

    function request(url, options) {
        options = options || {};
        var headers = Object.assign({ 'Accept': 'application/json' }, options.headers || {});
        var method = (options.method || 'GET').toUpperCase();
        if (method !== 'GET') {
            headers['RequestVerificationToken'] = getAntiForgeryToken();
            if (options.body) headers['Content-Type'] = 'application/json';
        }
        return fetch(url, {
            method: method,
            headers: headers,
            body: options.body,
            credentials: 'same-origin'
        }).then(parseResponse);
    }

    /** Like request(), but for FormData bodies (no JSON content-type). */
    function upload(url, formData) {
        return fetch(url, {
            method: 'POST',
            headers: { 'RequestVerificationToken': getAntiForgeryToken() },
            body: formData,
            credentials: 'same-origin'
        }).then(parseResponse);
    }

    function action(id, actionName, body) {
        return request('/api/vouchers/' + encodeURIComponent(id) + '/' + actionName, {
            method: 'POST',
            body: JSON.stringify(body || {})
        });
    }

    var Service = {
        getDefaults: function () {
            return request('/api/vouchers/defaults');
        },
        getJournalTypes: function () {
            return request('/api/vouchers/journal-types');
        },
        getFiscalYears: function () {
            return request('/api/vouchers/fiscal-years');
        },
        searchAccounts: function (query) {
            var url = '/api/vouchers/subsidiaries';
            if (query) url += '?q=' + encodeURIComponent(query);
            return request(url);
        },
        /** Whole ordered account tree (group → general → subsidiary). */
        getAccountTree: function (query) {
            var url = '/api/vouchers/account-tree';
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
        },
        postDocument: function (id) { return action(id, 'post'); },
        copyDocument: function (id) { return action(id, 'copy'); },
        reverseDocument: function (id, reason, reversalDate) {
            return action(id, 'reverse', { reason: reason || '', reversalDate: reversalDate || '' });
        },
        voidDocument: function (id, reason) {
            return action(id, 'void', { reason: reason || '' });
        },
        getAttachments: function (id) {
            return request('/api/vouchers/' + encodeURIComponent(id) + '/attachments');
        },
        uploadAttachment: function (id, file) {
            var fd = new FormData();
            fd.append('file', file);
            return upload('/api/vouchers/' + encodeURIComponent(id) + '/attachments', fd);
        }
    };

    root.RhynoAccounting = root.RhynoAccounting || {};
    root.RhynoAccounting.Service = Service;
})(typeof window !== 'undefined' ? window : globalThis);
