/**
 * ─────────────────────────────────────────────────────────────────
 *  Rhyno ERP — Persistent Shell Tab Manager
 *  Multi-Tab Enterprise Shell (Rahkaran-inspired)
 *
 *  Implements:
 *    • Centralized tab store (localStorage-persisted)
 *    • Tab bar rendering below the main header
 *    • iframe-based tab content (state retention — Option B)
 *    • Loading spinner / progress bar during tab loads
 *    • Tab bar auto-hides when no tabs are open
 *    • Deep-link seeding: opening /Some/Page directly opens it in a tab
 *    • Hides the static server-rendered body once the shell is active
 *
 *  Vanilla JS — no external dependencies.
 * ─────────────────────────────────────────────────────────────────
 */
(function () {
    'use strict';

    var STORAGE_KEY = 'rhyno.tabs.v1';
    // ── State ─────────────────────────────────────────────────────
    var tabs = [];
    var activeTabId = null;
    var initialized = false;

    // ── DOM refs (resolved lazily) ────────────────────────────────
    var elTabBar = null;
    var elWorkspace = null;

    // ── Utils ─────────────────────────────────────────────────────
    function normalizeUrl(url) {
        if (!url) return url;
        // Strip a trailing _tab param if re-opening an already-normalized URL
        var sep = url.indexOf('?') >= 0 ? '&' : '?';
        var u = new URL(url, window.location.origin);
        u.searchParams.delete('_tab');
        var clean = u.pathname + u.search + u.hash;
        return clean;
    }

    function buildTabUrl(url) {
        // IMPORTANT: _tab=1 must go BEFORE the hash (#) so the server
        // can detect it via Request.Query and switch to _TabLayout.
        // Hash fragments are client-side only and never sent to the server.
        var clean = normalizeUrl(url);
        var hashPart = '';
        var hashIdx = clean.indexOf('#');
        if (hashIdx >= 0) {
            hashPart = clean.substring(hashIdx);
            clean = clean.substring(0, hashIdx);
        }
        var sep = clean.indexOf('?') >= 0 ? '&' : '?';
        return clean + sep + '_tab=1' + hashPart;
    }

    function makeId(url) {
        var clean = normalizeUrl(url);
        return clean.split('#')[0].replace(/\/+$/, '') || '/';
    }

    function escapeHtml(str) {
        // NOTE: \x26 = '&' — written as hex escapes so HTML-entity auto-formatters
        // do not decode the entity literals in the source file.
        return String(str == null ? '' : str)
            .replace(/&/g, '\x26amp;')
            .replace(/</g, '\x26lt;')
            .replace(/>/g, '\x26gt;')
            .replace(/"/g, '\x26quot;')
            .replace(/'/g, '\x26#39;');
    }

    function faNum(n) {
        try {
            return Number(n || 0).toLocaleString('fa-IR');
        } catch (e) {
            return n;
        }
    }

    function currentPath() {
        return normalizeUrl(window.location.pathname + window.location.search + window.location.hash) || '/';
    }

    function isShellPage() {
        if (window.top !== window.self) return false;
        // Pages that must NOT boot the shell:
        //  - tab-content iframes (_tab=1 → _TabLayout has no tab containers)
        //  - login / identity pages (Layout = null)
        var q = window.location.search || '';
        if (q.indexOf('_tab=') >= 0) return false;
        return !!document.getElementById('rhynoTabBar') && !!document.getElementById('rhynoWorkspace');
    }

    function persist() {
        try {
            var data = {
                activeTabId: activeTabId,
                tabs: tabs.map(function (t) {
                    return { id: t.id, title: t.title, url: t.url, icon: t.icon, fixed: !!t.fixed };
                })
            };
            localStorage.setItem(STORAGE_KEY, JSON.stringify(data));
        } catch (e) { /* private mode — ignore */ }
    }

    // ── Store actions ─────────────────────────────────────────────
    function openTab(url, title, icon, opts) {
        opts = opts || {};
        url = normalizeUrl(url);
        if (!url) return;

        var id = opts.id || makeId(url);
        var existing = tabs.find(function (t) { return t.id === id; });

        if (existing) {
            setActive(existing.id);
            return existing;
        }

        var tab = {
            id: id,
            title: title || id,
            url: url,
            icon: icon || 'bi-file-earmark',
            fixed: !!opts.fixed,
            isActive: false
        };
        tabs.push(tab);
        setActive(tab.id);
        return tab;
    }

    function setActive(id) {
        if (activeTabId === id) {
            render();
            return;
        }
        activeTabId = id;
        tabs.forEach(function (t) { t.isActive = (t.id === id); });
        persist();
        render();
    }

    function closeTab(id) {
        var idx = tabs.findIndex(function (t) { return t.id === id; });
        if (idx < 0) return;

        // Never allow closing fixed tabs
        if (tabs[idx].fixed) return;

        var wasActive = tabs[idx].isActive;
        tabs.splice(idx, 1);

        if (tabs.length === 0) {
            activeTabId = null;
        } else if (wasActive) {
            var next = tabs[idx - 1] || tabs[0];
            activeTabId = next ? next.id : null;
            tabs.forEach(function (t) { t.isActive = (t.id === activeTabId); });
        }

        persist();
        render();
    }
    // ── Rendering ─────────────────────────────────────────────────
    function render() {
        if (!initialized) return;
        if (!elTabBar) elTabBar = document.getElementById('rhynoTabBar');
        if (!elWorkspace) elWorkspace = document.getElementById('rhynoWorkspace');

        var mainContent = document.getElementById('mainContentArea');
        var tabColumn = document.querySelector('.rhyno-tab-column');

        // State B — Zero tabs open (initial Home load or after closing the last tab):
        // .rhyno-tab-column and #rhynoWorkspace are strictly hidden (0px height).
        // #mainContentArea (Desktop Home) is visible flush at the top.
        if (tabs.length === 0) {
            activeTabId = null;
            if (tabColumn) {
                tabColumn.classList.add('is-hidden');
            }
            if (elWorkspace) {
                elWorkspace.classList.add('is-hidden');
            }
            if (mainContent) {
                mainContent.classList.remove('is-hidden');
                mainContent.style.removeProperty('display');
            }
            if (elTabBar) {
                elTabBar.innerHTML = '';
            }
            renderWorkspace();
            syncSidebarActiveState();
            return;
        }

        // State A — At least 1 tab is open (tabs.length > 0):
        // Ensure activeTabId points to a valid tab.
        if (!activeTabId || !tabs.some(function (t) { return t.id === activeTabId; })) {
            activeTabId = tabs[0].id;
            tabs.forEach(function (t) { t.isActive = (t.id === activeTabId); });
        }

        // #mainContentArea is strictly hidden.
        if (mainContent) {
            mainContent.classList.add('is-hidden');
            mainContent.style.removeProperty('display');
        }
        // .rhyno-tab-column and #rhynoWorkspace are strictly visible.
        if (tabColumn) {
            tabColumn.classList.remove('is-hidden');
            tabColumn.style.removeProperty('display');
        }
        if (elWorkspace) {
            elWorkspace.classList.remove('is-hidden');
            elWorkspace.style.removeProperty('display');
        }

        renderTabBar();
        renderWorkspace();
        syncSidebarActiveState();
    }

    function renderTabBar() {
        if (!elTabBar) elTabBar = document.getElementById('rhynoTabBar');
        if (!elTabBar) return;

        var barHost = elTabBar.parentElement;
        if (!barHost) return;

        if (tabs.length === 0) {
            barHost.classList.add('rhyno-tab-bar-hidden');
            elTabBar.innerHTML = '';
            return;
        }
        barHost.classList.remove('rhyno-tab-bar-hidden');

        var html = '';

        tabs.forEach(function (tab, index) {
            var isActive = tab.id === activeTabId;
            var closeBtn = tab.fixed
                ? ''
                : '<button type="button" class="rhyno-tab-close" data-tab-close="' + escapeHtml(tab.id) + '" title="بستن تب" aria-label="بستن تب">' +
                '<svg viewBox="0 0 12 12" width="10" height="10" fill="none"><path d="M3 3L9 9M9 3L3 9" stroke="currentColor" stroke-width="1.4" stroke-linecap="round"/></svg>' +
                '</button>';

            html += '<div class="rhyno-tab ' + (isActive ? 'active' : '') + (tab.fixed ? ' fixed' : '') + '" ' +
                'data-tab-id="' + escapeHtml(tab.id) + '" data-tab-index="' + index + '" role="tab" aria-selected="' + (isActive ? 'true' : 'false') + '">' +
                '<i class="bi ' + escapeHtml(tab.icon) + ' rhyno-tab-icon"></i>' +
                '<span class="rhyno-tab-title">' + escapeHtml(tab.title) + '</span>' +
                closeBtn +
                '</div>';
        });

        elTabBar.innerHTML = html;
    }

    function renderWorkspace() {
        if (!elWorkspace) elWorkspace = document.getElementById('rhynoWorkspace');
        if (!elWorkspace) return;

        // Removes iframes for closed tabs; keeps DOM node per open tab (state retention)
        var existingFrames = {};
        [].slice.call(elWorkspace.querySelectorAll('iframe.rhyno-tab-frame')).forEach(function (frame) {
            existingFrames[frame.getAttribute('data-tab-id')] = frame;
        });

        var usedIds = {};
        tabs.forEach(function (tab) {
            usedIds[tab.id] = true;

            var frame = existingFrames[tab.id];
            if (!frame) {
                frame = document.createElement('iframe');
                frame.className = 'rhyno-tab-frame';
                frame.setAttribute('data-tab-id', tab.id);
                frame.setAttribute('data-tab-url', tab.url);
                frame.setAttribute('frameborder', '0');
                frame.setAttribute('allowfullscreen', 'true');
                elWorkspace.appendChild(frame);

                // Loading state
                var loadingEl = document.createElement('div');
                loadingEl.className = 'rhyno-tab-loading';
                loadingEl.innerHTML = '<div class="rhyno-spinner"></div><span>در حال بارگذاری...</span>';
                frame.parentNode.insertBefore(loadingEl, frame);

                frame.addEventListener('load', function () {
                    if (loadingEl && loadingEl.parentNode) loadingEl.parentNode.removeChild(loadingEl);
                    frame.classList.remove('rhyno-tab-loading-frame');
                });

                frame.src = buildTabUrl(tab.url);
                frame.classList.add('rhyno-tab-loading-frame');
            }

            // Visibility: only the active tab is displayed
            var isActive = (tab.id === activeTabId);
            frame.style.display = isActive ? '' : 'none';
            frame.classList.toggle('rhyno-tab-frame-active', isActive);
        });

        // Remove frames whose tab no longer exists
        Object.keys(existingFrames).forEach(function (id) {
            if (!usedIds[id]) {
                var frame = existingFrames[id];
                var loading = frame.previousElementSibling;
                if (loading && loading.classList && loading.classList.contains('rhyno-tab-loading')) {
                    loading.parentNode.removeChild(loading);
                }
                frame.parentNode.removeChild(frame);
            }
        });
    }

    function syncSidebarActiveState() {
        // Highlight the sidebar item matching the active tab URL
        var activeTab = tabs.find(function (t) { return t.id === activeTabId; });
        document.querySelectorAll('#appSidebar a.menu-item, #appSidebar a.sidebar-link, .rhyno-sidebar a.menu-item, .rhyno-sidebar a.sidebar-link').forEach(function (a) {
            var href = a.getAttribute('href') || '';
            var tabUrl = activeTab ? (activeTab.url || '') : '';
            if (!tabUrl) {
                a.classList.remove('active');
                return;
            }
            var cleanHref = normalizeUrl(href);
            var isMatch = cleanHref === tabUrl ||
                (tabUrl !== '/' && cleanHref.indexOf(tabUrl) === 0);
            a.classList.toggle('active', isMatch);
        });
    }

    // ── GET-only link guard ───────────────────────────────────────
    // The tab system must ONLY hijack pure GET navigation links (<a>).
    // POST form submissions and AJAX endpoints (e.g. /Mowadiyan/SaveSettings)
    // must never be rewritten into a tab URL, otherwise the framework returns
    // 404 for the missing GET handler on a [HttpPost] action.
    function isSubmitControl(node) {
        var el = node && node.closest ? node.closest('button[type="submit"], input[type="submit"], input[type="image"]') : null;
        return !!el;
    }

    function isWithinPostForm(link) {
        var form = link.closest('form');
        if (!form) return false;
        var method = (form.getAttribute('method') || 'get').toLowerCase();
        if (method === 'post') return true;

        // If the link's href matches the form's action attribute, the anchor is acting
        // as the form action target — do not treat it as a tab navigation link.
        var action = form.getAttribute('action') || '';
        var href = link.getAttribute('href') || '';
        return !!action && !!href && (action.indexOf(href) >= 0 || href.indexOf(action) >= 0);
    }

    function shouldInterceptLink(link, e) {
        var href = link.getAttribute('href');
        if (!href || href === '#' || href.indexOf('javascript:') === 0) return false;
        // Only intercept same-origin, non-download, no-target links (GET navigation)
        if (link.hasAttribute('download') || link.hasAttribute('target')) return false;

        // Never hijack file-download / export endpoints into an iframe tab —
        // those return binary attachments, not HTML views, and would otherwise
        // hang forever on the "در حال بارگذاری..." spinner.
        if (link.hasAttribute('data-export-excel') || link.hasAttribute('data-export')) return false;
        if (link.hasAttribute('data-no-tab')) return false;
        if (/\/(Export|Download|File|Attachment)/i.test(href)) return false;

        // 1) Never hijack clicks on form submission controls.
        if (isSubmitControl(e && e.target)) return false;

        // 2) Never hijack links nested inside a POST form (or a form's action target).
        if (isWithinPostForm(link)) return false;

        // 3) Bug-fix guard: on a submit, the target may bubble up to a surrounding <a>.
        //    If the originating event is a form submission, we must NOT rewrite the URL.
        var form = link.closest('form');
        if (form && (e && e.target && e.target.form)) return false;

        // 4) Skip explicit AJAX/unobtrusive-AJAX links — those are handled elsewhere.
        if (link.hasAttribute('data-ajax') || link.hasAttribute('data-ajax-url')) return false;

        return true;
    }

    // ── Tab Context Menu (Right-Click) ────────────────────────────────
    function showTabContextMenu(x, y, tabId) {
        hideTabContextMenu();

        var menu = document.createElement('div');
        menu.id = 'rhynoTabContextMenu';
        menu.className = 'rhyno-tab-context-menu';
        menu.style.cssText = 'position:fixed;z-index:99999;left:' + x + 'px;top:' + y + 'px;';

        var totalTabs = tabs.length;
        var fixedCount = tabs.filter(function (t) { return t.fixed; }).length;
        var closableCount = totalTabs - fixedCount;

        // "Close other pages" — only show if there is more than 1 tab
        if (closableCount > 1 || (closableCount === 1 && fixedCount > 0)) {
            var closeOthers = document.createElement('button');
            closeOthers.type = 'button';
            closeOthers.className = 'rhyno-tab-context-item';
            closeOthers.innerHTML = '<svg viewBox="0 0 16 16" width="14" height="14" fill="none"><path d="M4 4L12 12M12 4L4 12" stroke="currentColor" stroke-width="1.6" stroke-linecap="round"/></svg> بستن سایر صفحات';
            closeOthers.addEventListener('click', function () {
                closeOtherTabs(tabId);
                hideTabContextMenu();
            });
            menu.appendChild(closeOthers);
        }

        // "Close all pages"
        if (closableCount > 0) {
            var closeAll = document.createElement('button');
            closeAll.type = 'button';
            closeAll.className = 'rhyno-tab-context-item';
            closeAll.innerHTML = '<svg viewBox="0 0 16 16" width="14" height="14" fill="none"><path d="M3 3H13V13H3V3Z" stroke="currentColor" stroke-width="1.4" stroke-linecap="round" stroke-linejoin="round" fill="none"/><path d="M6 1V3M10 1V3" stroke="currentColor" stroke-width="1.4" stroke-linecap="round"/></svg> بستن همه صفحات';
            closeAll.addEventListener('click', function () {
                closeAllTabs(tabId);
                hideTabContextMenu();
            });
            menu.appendChild(closeAll);
        }

        // If no closable items, show a disabled message
        if (menu.children.length === 0) {
            var empty = document.createElement('div');
            empty.className = 'rhyno-tab-context-item disabled';
            empty.textContent = 'هیچ تب قابل بستنی وجود ندارد';
            menu.appendChild(empty);
        }

        document.body.appendChild(menu);

        // Reposition if menu overflows viewport
        var rect = menu.getBoundingClientRect();
        if (rect.right > window.innerWidth) {
            menu.style.left = (window.innerWidth - rect.width - 8) + 'px';
        }
        if (rect.bottom > window.innerHeight) {
            menu.style.top = (window.innerHeight - rect.height - 8) + 'px';
        }
    }

    function hideTabContextMenu() {
        var menu = document.getElementById('rhynoTabContextMenu');
        if (menu) {
            menu.parentNode.removeChild(menu);
        }
    }

    function closeOtherTabs(keepTabId) {
        var idsToRemove = tabs
            .filter(function (t) { return t.id !== keepTabId && !t.fixed; })
            .map(function (t) { return t.id; });

        idsToRemove.forEach(function (id) {
            closeTab(id);
        });
    }

    function closeAllTabs(exceptTabId) {
        var idsToRemove = tabs
            .filter(function (t) { return !t.fixed; })
            .map(function (t) { return t.id; });

        idsToRemove.forEach(function (id) {
            closeTab(id);
        });
    }

    // ── Event wiring ──────────────────────────────────────────────
    function wireEvents() {
        // Sidebar menu item clicks → open tab (ONLY for pure GET navigation links;
        // POST forms and AJAX endpoints are excluded by shouldInterceptLink).
        document.addEventListener('click', function (e) {
            var link = e.target.closest('a.menu-item[href], a.sidebar-link[href], .desktop-toolbar a[href], .rahkaran-widget-card[href], .rk-list-item[href]');
            if (!link) return;
            if (!shouldInterceptLink(link, e)) return;

            e.preventDefault();
            openTabFromLink(link);
        });

        // Tab bar: activate / close
        var barHost = document.getElementById('rhynoTabBarHost');
        if (barHost) {
            barHost.addEventListener('click', function (e) {
                var closeBtn = e.target.closest('[data-tab-close]');
                if (closeBtn) {
                    e.stopPropagation();
                    closeTab(closeBtn.getAttribute('data-tab-close'));
                    return;
                }

                var tabEl = e.target.closest('.rhyno-tab[data-tab-id]');
                if (tabEl) {
                    setActive(tabEl.getAttribute('data-tab-id'));
                }
            });

            // ── Right-click context menu on tabs ────────────────────────
            barHost.addEventListener('contextmenu', function (e) {
                var tabEl = e.target.closest('.rhyno-tab[data-tab-id]');
                if (!tabEl) return;

                e.preventDefault();
                e.stopPropagation();

                var tabId = tabEl.getAttribute('data-tab-id');
                showTabContextMenu(e.clientX, e.clientY, tabId);
            });
        }

        // ── Close context menu on any click outside ──────────────────
        document.addEventListener('click', function (e) {
            var menu = document.getElementById('rhynoTabContextMenu');
            if (menu && !menu.contains(e.target)) {
                hideTabContextMenu();
            }
        });

        // ── Close context menu on Escape ────────────────────────────
        document.addEventListener('keydown', function (e) {
            if (e.key === 'Escape') {
                hideTabContextMenu();
            }
        });
    }

    function openTabFromLink(link) {
        var href = link.getAttribute('href');
        var title = '';
        var icon = '';

        var titleEl = link.querySelector('.link-text, .tab-link-text, .widget-title, strong, h1, h2, h3, h4, h5, h6, span');
        if (titleEl) title = titleEl.textContent.trim();
        if (!title) title = link.textContent.trim();

        var iconEl = link.querySelector('i.bi, .menu-icon');
        if (iconEl) {
            var cls = (iconEl.className || '').split(/\s+/).filter(function (c) { return c.indexOf('bi-') === 0; });
            icon = cls[0] || 'bi-file-earmark';
        }

        openTab(href, title, icon);
    }

    // ── Init ──────────────────────────────────────────────────────
    function seedFromCurrentUrl() {
        // If the user deep-links to a real page (not just "/"), open it as a new
        // active tab.
        var path = currentPath();
        if (!path || path === '/' || path === '/Home/Index') return;

        var alreadyOpen = tabs.some(function (t) { return t.id === makeId(path); });
        if (alreadyOpen) return;

        // Try to grab a nice title/icon from the sidebar, falling back to path
        var title = path;
        var icon = 'bi-file-earmark';
        document.querySelectorAll('#appSidebar a.menu-item[href], #appSidebar a.sidebar-link[href]').forEach(function (a) {
            var cleanHref = normalizeUrl(a.getAttribute('href') || '');
            if (cleanHref === path || (path !== '/' && cleanHref.indexOf(path) === 0)) {
                var t = a.querySelector('span, .link-text');
                if (t && t.textContent.trim()) title = t.textContent.trim();
                var i = a.querySelector('i.bi, .menu-icon');
                if (i) {
                    var cls = (i.className || '').split(/\s+/).filter(function (c) { return c.indexOf('bi-') === 0; });
                    if (cls[0]) icon = cls[0];
                }
            }
        });

        tabs.push({
            id: makeId(path),
            title: title,
            url: path,
            icon: icon,
            fixed: false
        });
        activeTabId = makeId(path);
        tabs.forEach(function (t) { t.isActive = (t.id === activeTabId); });
    }

    function restoreOrInit() {
        var restored = null;
        try { restored = JSON.parse(localStorage.getItem(STORAGE_KEY)); } catch (e) { restored = null; }

        // Purge any legacy 'home' or '/' tabs from localStorage and sessionStorage
        function isHomeTab(t) {
            if (!t) return true;
            var cleanUrl = normalizeUrl(t.url || '');
            return t.id === 'home' || cleanUrl === '/' || cleanUrl === '/Home' || cleanUrl === '/Home/Index' || t.title === 'میز کار';
        }

        if (restored && Array.isArray(restored.tabs) && restored.tabs.length > 0) {
            tabs = restored.tabs.filter(function (t) {
                return t && t.id && !isHomeTab(t);
            });
            activeTabId = (restored.activeTabId && !isHomeTab({ id: restored.activeTabId, url: restored.activeTabId }))
                ? restored.activeTabId
                : (tabs[0] ? tabs[0].id : null);
        } else {
            tabs = [];
            activeTabId = null;
        }

        // Also clean up any sessionStorage legacy keys if present
        try {
            sessionStorage.removeItem(STORAGE_KEY);
            sessionStorage.removeItem('rhyno.tabs');
        } catch (e) { /* ignore */ }

        if (activeTabId && !tabs.some(function (t) { return t.id === activeTabId; })) {
            activeTabId = tabs[0] ? tabs[0].id : null;
        }
        tabs.forEach(function (t) { t.isActive = (t.id === activeTabId); });

        persist();
    }
    function init() {
        if (initialized) return;

        if (!isShellPage()) {
            // Non-shell page (login, identity, _tab content inside iframes):
            // show the static @RenderBody() content since the tab system
            // should not activate here. (Bug 1 / Bug 2 fix)
            document.body.classList.add('rhyno-shell-fallback');
            return;
        }

        elTabBar = document.getElementById('rhynoTabBar');
        elWorkspace = document.getElementById('rhynoWorkspace');
        if (!elTabBar || !elWorkspace) return;

        // Activate the persistent shell: hides the static @RenderBody() region
        document.body.classList.add('rhyno-shell-active');

        restoreOrInit();
        seedFromCurrentUrl();
        initialized = true;
        wireEvents();
        render();
    }

    // ── Public API ────────────────────────────────────────────────
    window.RhynoTabs = {
        init: init,
        open: function (url, title, icon, opts) {
            if (window.top !== window.self && window.parent && window.parent.RhynoTabs && window.parent.RhynoTabs !== window.RhynoTabs) {
                return window.parent.RhynoTabs.open(url, title, icon, opts);
            }
            return openTab(url, title, icon, opts);
        },
        activate: setActive,
        close: closeTab,
        getTabs: function () { return tabs.slice(); },
        getActiveTabId: function () { return activeTabId; }
    };

    // Auto-init when DOM is ready
    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', init);
    } else {
        init();
    }
})();