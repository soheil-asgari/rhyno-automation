/**
 * Rhyno ERP — AccountPicker
 *
 * Rahkaran-style account lookup: a flat search combobox with a filterable
 * hierarchical tree (گروه › کل › معین) and a recent-accounts strip.
 * Renders into a host element; callbacks receive the selected account.
 *
 * Usage:
 *   var picker = RhynoAccounting.createAccountPicker(hostEl, {
 *       onSelect: function (account) { ... },
 *       onClear: function () { ... }
 *   });
 *   picker.setValue({ code, name });
 *   picker.destroy();
 */
(function (root) {
    'use strict';

    var Utils = root.RhynoAccounting.Utils;
    var Service = root.RhynoAccounting.Service;

    var RECENT_KEY = 'accRecentAccounts';
    var RECENT_MAX = 8;

    function loadRecent() {
        try {
            var raw = JSON.parse(root.localStorage.getItem(RECENT_KEY) || '[]');
            return Array.isArray(raw) ? raw : [];
        } catch (e) { return []; }
    }

    function saveRecent(account) {
        if (!account || !account.id) return;
        try {
            var list = loadRecent().filter(function (a) { return String(a.id) !== String(account.id); });
            list.unshift({ id: account.id, code: account.code, name: account.name });
            root.localStorage.setItem(RECENT_KEY, JSON.stringify(list.slice(0, RECENT_MAX)));
        } catch (e) { /* storage unavailable */ }
    }

    /** Shared account-tree cache: fetched once per page, filtered client-side. */
    var treeCache = null;
    var treePromise = null;

    function loadTree() {
        if (treeCache) return Promise.resolve(treeCache);
        if (!treePromise) {
            treePromise = Service.getAccountTree('').then(function (data) {
                treeCache = Array.isArray(data) ? data : [];
                return treeCache;
            }).catch(function (err) {
                treePromise = null;
                throw err;
            });
        }
        return treePromise;
    }

    function filterTree(term) {
        var t = Utils.toEnglishDigits(term || '').trim().toLowerCase();
        if (!t) return treeCache;
        return treeCache.filter(function (a) {
            return (a.code || '').toLowerCase().indexOf(t) >= 0 ||
                (a.name || '').toLowerCase().indexOf(t) >= 0 ||
                (a.generalCode || '').toLowerCase().indexOf(t) >= 0 ||
                (a.generalName || '').toLowerCase().indexOf(t) >= 0 ||
                (a.groupCode || '').toLowerCase().indexOf(t) >= 0 ||
                (a.groupName || '').toLowerCase().indexOf(t) >= 0;
        });
    }

    function createAccountPicker(host, options) {
        options = options || {};
        var onSelect = options.onSelect || function () {};
        var onClear = options.onClear || function () {};
        var searchFn = options.searchFn || null;   // custom (e.g. floating details) → server search
        var emptyText = options.emptyText || 'حسابی یافت نشد';
        var placeholder = options.placeholder || 'کد یا نام معین…';

        var wrap = document.createElement('div');
        wrap.className = 'acc-picker';

        var input = document.createElement('input');
        input.type = 'text';
        input.className = 'acc-picker-input';
        input.autocomplete = 'off';
        input.setAttribute('role', 'combobox');
        input.setAttribute('aria-expanded', 'false');
        input.setAttribute('aria-autocomplete', 'list');
        input.placeholder = placeholder;

        var clearBtn = document.createElement('button');
        clearBtn.type = 'button';
        clearBtn.className = 'acc-picker-clear';
        clearBtn.setAttribute('aria-label', 'پاک کردن حساب');
        clearBtn.innerHTML = '&times;';
        clearBtn.hidden = true;

        var list = document.createElement('div');
        list.className = 'acc-picker-list';
        list.setAttribute('role', 'listbox');
        list.hidden = true;

        wrap.appendChild(input);
        wrap.appendChild(clearBtn);
        host.appendChild(wrap);
        // Dropdown lives in <body> so overflow:auto grid cells never clip it.
        document.body.appendChild(list);

        var items = [];
        var groups = [];
        var activeIndex = -1;
        var requestSeq = 0;
        var destroyed = false;
        var selected = null;

        function positionList() {
            var r = input.getBoundingClientRect();
            var width = Math.max(r.width, 340);
            var maxH = 300;
            var spaceBelow = root.innerHeight - r.bottom - 6;
            var spaceAbove = r.top - 6;
            var openUp = spaceBelow < Math.min(maxH, 160) && spaceAbove > spaceBelow;
            list.style.width = width + 'px';
            list.style.maxHeight = Math.min(maxH, Math.max(120, openUp ? spaceAbove : spaceBelow)) + 'px';
            list.style.right = (root.innerWidth - r.right) + 'px';
            list.style.left = 'auto';
            list.style.top = openUp ? 'auto' : (r.bottom + 1) + 'px';
            list.style.bottom = openUp ? (root.innerHeight - r.top + 1) + 'px' : 'auto';
        }

        function showList() {
            list.hidden = false;
            positionList();
            input.setAttribute('aria-expanded', 'true');
        }

        function close() {
            list.hidden = true;
            input.setAttribute('aria-expanded', 'false');
            activeIndex = -1;
        }

        function onReposition() { if (!list.hidden) positionList(); }
        root.addEventListener('resize', onReposition);
        document.addEventListener('scroll', onReposition, true);

        function renderMessage(text, kind) {
            groups = [];
            list.innerHTML = '<div class="acc-picker-msg ' + (kind || '') + '">' + Utils.escapeHtml(text) + '</div>';
            showList();
        }

        function itemHtml(item, i) {
            return '<div class="acc-picker-item' + (i === activeIndex ? ' active' : '') + '" role="option" data-index="' + i + '" aria-selected="' + (i === activeIndex) + '">' +
                '<span class="acc-picker-code">' + Utils.escapeHtml(item.code) + '</span>' +
                '<span class="acc-picker-name">' + Utils.escapeHtml(item.name) + '</span>' +
                '<span class="acc-picker-path">' + Utils.escapeHtml(item.groupName || '') + ' › ' + Utils.escapeHtml(item.generalName || '') + '</span>' +
                '</div>';
        }

        function renderItems() {
            if (!items.length) {
                renderMessage(emptyText, 'empty');
                return;
            }
            var html = '';
            var flatIndex = 0;
            // Grouped (tree) rendering when every item carries a group label.
            var useGroups = !searchFn && groups.length;
            if (useGroups) {
                groups.forEach(function (g) {
                    html += '<div class="acc-picker-group">' + Utils.escapeHtml(g.label) + '</div>';
                    g.items.forEach(function (item) {
                        html += itemHtml(item, flatIndex++);
                    });
                });
            } else {
                items.forEach(function (item, i) { html += itemHtml(item, i); });
            }
            var recent = !searchFn ? loadRecent() : [];
            if (recent.length) {
                html += '<div class="acc-picker-group">آخرین حساب‌های استفاده‌شده</div>';
                recent.forEach(function (a) {
                    html += '<div class="acc-picker-item acc-picker-recent" role="option" data-recent-id="' + Utils.escapeHtml(a.id) + '">' +
                        '<span class="acc-picker-code">' + Utils.escapeHtml(a.code) + '</span>' +
                        '<span class="acc-picker-name">' + Utils.escapeHtml(a.name) + '</span></div>';
                });
            }
            list.innerHTML = html;
            showList();
        }

        /** The × only appears while a filled cell has focus. */
        function syncClearBtn() {
            clearBtn.hidden = !(selected && document.activeElement === input);
        }

        function choose(item) {
            if (!item) return;
            selected = item;
            input.value = item.code || '';
            input.title = item.name || '';
            close();
            saveRecent(item);
            // onSelect owns focus (the grid advances to the next cell). Re-focusing
            // this input here would yank the caret back and reopen the dropdown on
            // top of the cell the user is now trying to type in.
            onSelect(item);
            syncClearBtn();
        }

        function chooseRecent(id) {
            var all = treeCache || [];
            var found = null;
            for (var i = 0; i < all.length; i++) {
                if (String(all[i].id) === String(id)) { found = all[i]; break; }
            }
            if (found) choose(found);
        }

        function runSearch(query) {
            var seq = ++requestSeq;
            // A dependent picker (floating detail) has nothing to search until its
            // parent subsidiary is chosen: say so instead of showing a blank list.
            if (options.dependsOnAccount && options.isBlocked && options.isBlocked()) {
                renderMessage(emptyText, 'blocked');
                return;
            }
            renderMessage('در حال جستجو…', 'loading');
            var promise = searchFn ? searchFn(query) : loadTree().then(function () { return filterTree(query); });
            promise.then(function (data) {
                if (destroyed || seq !== requestSeq) return;
                items = Array.isArray(data) ? data : [];
                groups = [];
                if (!searchFn && items.length) {
                    // Group results by (group › general) preserving the server's order.
                    var lastKey = null;
                    items.forEach(function (a) {
                        var key = a.groupCode + '|' + a.generalCode;
                        if (key !== lastKey) {
                            groups.push({ label: (a.groupName || '') + ' › ' + (a.generalCode || '') + ' ' + (a.generalName || ''), items: [] });
                            lastKey = key;
                        }
                        groups[groups.length - 1].items.push(a);
                    });
                }
                activeIndex = items.length ? 0 : -1;
                renderItems();
            }).catch(function () {
                if (destroyed || seq !== requestSeq) return;
                renderMessage('خطا در دریافت حساب‌ها', 'error');
            });
        }

        var debouncedSearch = Utils.debounce(function () {
            runSearch(input.value.trim());
        }, 200);

        input.addEventListener('input', function () {
            selected = null;
            clearBtn.hidden = true;
            debouncedSearch();
        });

        input.addEventListener('focus', function () {
            runSearch(input.value.trim());
            syncClearBtn();
        });

        // The × is a focus affordance: shown only while the cell holds a value and is being edited.
        input.addEventListener('blur', function () {
            syncClearBtn();
            // Moving to the next cell must drop this dropdown; otherwise its list
            // stays floating over the grid and intercepts the next click.
            close();
        });

        input.addEventListener('keydown', function (e) {
            if (e.key === 'ArrowDown') {
                e.preventDefault();
                if (list.hidden) { runSearch(input.value.trim()); return; }
                activeIndex = Math.min(activeIndex + 1, items.length - 1);
                renderItems();
            } else if (e.key === 'ArrowUp') {
                e.preventDefault();
                activeIndex = Math.max(activeIndex - 1, 0);
                renderItems();
            } else if (e.key === 'Enter') {
                if (!list.hidden && activeIndex >= 0 && items[activeIndex]) {
                    e.preventDefault();
                    e.stopPropagation();
                    choose(items[activeIndex]);
                }
            } else if (e.key === 'Escape') {
                close();
            } else if (e.key === 'Tab') {
                close();
            }
        });

        list.addEventListener('mousedown', function (e) {
            var recentRow = e.target.closest('[data-recent-id]');
            if (recentRow) {
                e.preventDefault();
                chooseRecent(recentRow.getAttribute('data-recent-id'));
                return;
            }
            var row = e.target.closest('.acc-picker-item');
            if (!row) return;
            e.preventDefault();
            choose(items[Number(row.getAttribute('data-index'))]);
        });

        list.addEventListener('mousemove', function (e) {
            var row = e.target.closest('.acc-picker-item');
            if (!row || row.hasAttribute('data-recent-id')) return;
            var idx = Number(row.getAttribute('data-index'));
            if (idx !== activeIndex) {
                activeIndex = idx;
                renderItems();
            }
        });

        clearBtn.addEventListener('click', function () {
            input.value = '';
            clearBtn.hidden = true;
            selected = null;
            items = [];
            close();
            onClear();
            input.focus();
        });

        document.addEventListener('mousedown', function onDocDown(e) {
            if (destroyed) {
                document.removeEventListener('mousedown', onDocDown);
                return;
            }
            if (!wrap.contains(e.target)) close();
        });

        return {
            /** The underlying text input, so the grid can enable/disable the cell. */
            inputEl: function () { return input; },
            setValue: function (account) {
                if (!account) {
                    input.value = '';
                    input.title = '';
                    clearBtn.hidden = true;
                    selected = null;
                    return;
                }
                selected = account;
                input.value = account.code || '';
                input.title = account.name || '';
                syncClearBtn();
            },
            getValue: function () { return selected; },
            focus: function () { input.focus(); },
            destroy: function () {
                destroyed = true;
                root.removeEventListener('resize', onReposition);
                document.removeEventListener('scroll', onReposition, true);
                wrap.remove();
                list.remove();
            }
        };
    }

    root.RhynoAccounting = root.RhynoAccounting || {};
    root.RhynoAccounting.createAccountPicker = createAccountPicker;
})(typeof window !== 'undefined' ? window : globalThis);
