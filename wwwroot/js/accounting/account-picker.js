/**
 * Rhyno ERP — AccountPicker
 *
 * Debounced, keyboard-navigable search combobox over subsidiary accounts.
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

    function createAccountPicker(host, options) {
        options = options || {};
        var onSelect = options.onSelect || function () {};
        var onClear = options.onClear || function () {};
        var searchFn = options.searchFn || function (q) { return Service.searchAccounts(q); };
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
        var activeIndex = -1;
        var requestSeq = 0;
        var destroyed = false;
        var selected = null;

        function positionList() {
            var r = input.getBoundingClientRect();
            var width = Math.max(r.width, 320);
            var maxH = 260;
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
            list.innerHTML = '<div class="acc-picker-msg ' + (kind || '') + '">' + Utils.escapeHtml(text) + '</div>';
            showList();
        }

        function renderItems() {
            if (!items.length) {
                renderMessage(emptyText, 'empty');
                return;
            }
            list.innerHTML = items.map(function (item, i) {
                return '<div class="acc-picker-item' + (i === activeIndex ? ' active' : '') + '" role="option" data-index="' + i + '" aria-selected="' + (i === activeIndex) + '">' +
                    '<span class="acc-picker-code">' + Utils.escapeHtml(item.code) + '</span>' +
                    '<span class="acc-picker-name">' + Utils.escapeHtml(item.name) + '</span>' +
                    '<span class="acc-picker-path">' + Utils.escapeHtml(item.groupName || '') + ' › ' + Utils.escapeHtml(item.generalName || '') + '</span>' +
                    '</div>';
            }).join('');
            showList();
        }

        function choose(item) {
            if (!item) return;
            selected = item;
            input.value = item.code || '';
            input.title = item.name || '';
            clearBtn.hidden = false;
            close();
            onSelect(item);
            input.focus();
        }

        function search(query) {
            var seq = ++requestSeq;
            renderMessage('در حال جستجو…', 'loading');
            searchFn(query).then(function (data) {
                if (destroyed || seq !== requestSeq) return;
                items = Array.isArray(data) ? data : [];
                activeIndex = items.length ? 0 : -1;
                renderItems();
            }).catch(function () {
                if (destroyed || seq !== requestSeq) return;
                renderMessage('خطا در دریافت حساب‌ها', 'error');
            });
        }

        var debouncedSearch = Utils.debounce(function () {
            search(input.value.trim());
        }, 250);

        input.addEventListener('input', function () {
            selected = null;
            clearBtn.hidden = !input.value;
            debouncedSearch();
        });

        input.addEventListener('focus', function () {
            if (!items.length) search(input.value.trim());
            else renderItems();
        });

        input.addEventListener('keydown', function (e) {
            if (e.key === 'ArrowDown') {
                e.preventDefault();
                if (list.hidden) { search(input.value.trim()); return; }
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
            var row = e.target.closest('.acc-picker-item');
            if (!row) return;
            e.preventDefault();
            choose(items[Number(row.getAttribute('data-index'))]);
        });

        list.addEventListener('mousemove', function (e) {
            var row = e.target.closest('.acc-picker-item');
            if (!row) return;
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
            setValue: function (account) {
                if (!account) {
                    input.value = '';
                    clearBtn.hidden = true;
                    selected = null;
                    return;
                }
                selected = account;
                input.value = account.code || '';
                input.title = account.name || '';
                clearBtn.hidden = false;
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
