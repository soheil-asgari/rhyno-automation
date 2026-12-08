# -*- coding: utf-8 -*-
"""Browser QA for the Rahkaran-style voucher form UX.

Drives the real data-entry flow and measures the result, so layout and
behaviour are checked instead of eyeballed: picker grouping, auto trailing
blank row, amount formatting, balance status, column alignment, save, reopen.

Run:  python tests/browser/voucher_form_ux_qa.py   (app on http://localhost:5124)
"""
import io
import json
import sys
import time

sys.stdout = io.TextIOWrapper(sys.stdout.buffer, encoding='utf-8', errors='replace')

from playwright.sync_api import sync_playwright

BASE = "http://localhost:5124"
CREATE = BASE + "/Finance/Vouchers/Create?_tab=1"
SHOTS = "artifacts"

RESULTS = []


def check(name, ok, detail=""):
    RESULTS.append((name, bool(ok), detail))
    print(("PASS " if ok else "FAIL ") + name + (("  -- " + str(detail)) if not ok else ""), flush=True)


def show_shell(page):
    """Direct URL load leaves .rahkaran-desktop hidden until the tab manager
    activates it; same step voucher_qa.py performs."""
    page.evaluate("""() => {
        document.querySelector('.rahkaran-desktop')?.classList.remove('is-hidden');
        const ob = document.querySelector('.onboarding-overlay');
        if (ob) { ob.style.display = 'none'; ob.style.pointerEvents = 'none'; }
    }""")


def form_target(page):
    """Return the frame that actually holds the BOOTED voucher form.

    A bare /Finance/Vouchers/Edit/N is served as the Rhyno shell: the top
    document contains a server-rendered #accountingDocument whose JS is
    deliberately NOT initialised (it is only the shell host), and the live
    form is rendered inside a `rhyno-tab-frame` iframe. A `?_tab=1` load
    renders the form top-level. So "has the element" is not enough — the
    shell host has the element but an empty grid. Pick the frame whose grid
    has real rows; fall back to any frame that has the element.
    """
    frames = [page] + [fr for fr in page.frames if fr is not page.main_frame]
    fallback = None
    for fr in frames:
        try:
            if fr.locator("#accountingDocument").count() == 0:
                continue
            if fallback is None:
                fallback = fr
            if fr.locator("tr.dg-row:not(.dg-filler)").count() > 0:
                return fr
        except Exception:
            pass
    return fallback or page


def open_form(page, url):
    page.goto(url, wait_until="domcontentloaded", timeout=45000)
    page.wait_for_timeout(1300)
    if page.locator("#accountingDocument").count() == 0 and not any(
            _safe_has(fr) for fr in page.frames if fr is not page.main_frame):
        page.locator("input[name='Input.Email']").fill("admin")
        page.locator("input[name='Input.Password']").fill("admin")
        page.locator("#rahkaranLoginForm button[type=submit]").click()
        page.wait_for_timeout(3000)
    page.wait_for_timeout(800)
    show_shell(page)
    target = form_target(page)
    target.wait_for_selector("#accountingDocument", state="attached", timeout=20000)
    return target


def _safe_has(frame):
    try:
        return frame.locator("#accountingDocument").count() > 0
    except Exception:
        return False


MEASURE = """() => {
  const qa = s => [...document.querySelectorAll(s)];
  const b = e => { const x = e.getBoundingClientRect(); return { l: Math.round(x.left), w: Math.round(x.width) }; };
  const key = e => e.dataset.col;
  const head = qa('.dg-table thead th').map(th => [key(th), b(th)]);
  const foot = qa('.dg-table tfoot td').map(td => [key(td), b(td), td.textContent.trim()]);
  const row = qa('.dg-table tbody tr:first-child td').map(td => [key(td), b(td)]);
  const mis = [];
  const hm = Object.fromEntries(head), fm = Object.fromEntries(foot.map(f => [f[0], f[1]]));
  row.forEach(([k, r]) => {
    if (hm[k] && (hm[k].l !== r.l || hm[k].w !== r.w)) mis.push('head/body ' + k);
    if (fm[k] && (fm[k].l !== r.l || fm[k].w !== r.w)) mis.push('foot/body ' + k);
  });
  const real = qa('tr.dg-row:not(.dg-filler)');
  return {
    rows: real.length,
    fillers: qa('tr.dg-filler').length,
    fillersInert: qa('tr.dg-filler').every(t => !t.getAttribute('data-id') && !t.querySelector('input,button')),
    misaligned: mis,
    foot: Object.fromEntries(foot.map(f => [f[0], f[2]])),
    status: document.querySelector('[data-total="status"]').textContent.trim(),
    lineCount: document.querySelector('[data-total="lineCount"]').textContent.trim(),
    hierarchy: qa('[data-hierarchy]').map(e => e.textContent.trim()),
    visibleClear: qa('.acc-picker-clear').filter(x => !x.hidden && x.offsetParent !== null).length,
  };
}"""


def run():
    errors = []
    with sync_playwright() as p:
        browser = p.chromium.launch(headless=True)
        page = browser.new_context(viewport={"width": 1440, "height": 900}).new_page()
        page.on("pageerror", lambda e: errors.append("pageerror: " + str(e)))
        page.on("console", lambda m: errors.append("console: " + m.text) if m.type == "error" else None)

        open_form(page, CREATE)
        # Wait until the grid has actually booted before measuring anything.
        page.wait_for_selector("tr.dg-row:not(.dg-filler)", timeout=20000)
        page.wait_for_timeout(500)
        say_rows = page  # the Create tab load renders the form in the top document

        m = page.evaluate(MEASURE)
        check("grid starts with two blank entry rows", m["rows"] == 2, m["rows"])
        check("grid box is padded with filler rows", m["fillers"] > 0, m["fillers"])
        check("filler rows are inert (no id, no inputs)", m["fillersInert"], m["fillers"])
        check("empty document status is neutral (not 'تراز نیست')", "خالی" in m["status"], m["status"])
        check("no clear (x) buttons on empty cells", m["visibleClear"] == 0, m["visibleClear"])

        def acc(row):
            return page.locator(f'#documentLinesGrid tbody tr:nth-child({row}) td[data-col="account"] .acc-picker-input')

        def detail(row):
            return page.locator(f'#documentLinesGrid tbody tr:nth-child({row}) td[data-col="level5"] .acc-picker-input')

        def amount(row, col):
            label = "بدهکار" if col == "debit" else "بستانکار"
            return page.locator(f'#documentLinesGrid tbody tr:nth-child({row}) td[data-col="{col}"] input[aria-label="{label}"]')

        check("floating-detail cell is blocked until an account is chosen",
              detail(1).get_attribute("readonly") is not None and detail(1).get_attribute("tabindex") == "-1",
              {"readonly": detail(1).get_attribute("readonly"), "tabindex": detail(1).get_attribute("tabindex")})

        # --- account picker: opens, grouped, searchable -------------------
        acc1 = acc(1)
        acc1.click()
        page.wait_for_timeout(800)
        groups = page.locator(".acc-picker-group:visible").count()
        items = page.locator(".acc-picker-item:visible").count()
        check("picker opens on focus with results", items > 0, items)
        check("picker results are grouped by group/general", groups > 0, groups)
        page.screenshot(path=f"{SHOTS}/acc-ux-picker.png")

        acc1.fill("11")
        page.wait_for_timeout(700)
        acc1.press("Enter")
        page.wait_for_timeout(400)
        m = page.evaluate(MEASURE)
        # Design: a fresh blank row is appended only once the LAST row is used,
        # so picking an account on row 1 of [_, _] must NOT add a third row yet.
        check("picking an account on a non-last row adds no row", m["rows"] == 2, m["rows"])
        check("hierarchy panel shows the picked account's group/general", m["hierarchy"][0] != "—", m["hierarchy"])

        # --- amounts -------------------------------------------------------
        deb = amount(1, "debit")
        deb.fill("1500000")
        deb.press("Tab")
        page.wait_for_timeout(300)
        check("amount gets thousand separators", deb.input_value() == "1,500,000", deb.input_value())
        check("floating-detail cell unlocks once an account is chosen",
              detail(1).get_attribute("readonly") is None, detail(1).get_attribute("readonly"))

        acc2 = acc(2)
        acc2.click()
        page.wait_for_timeout(700)
        acc2.fill("21")
        page.wait_for_timeout(700)
        acc2.press("Enter")
        page.wait_for_timeout(300)
        cred = amount(2, "credit")
        cred.fill("1200000")
        page.wait_for_timeout(300)

        m = page.evaluate(MEASURE)
        check("unbalanced entry shows 'تراز نیست'", "تراز نیست" in m["status"], m["status"])
        check("difference shown in status bar", m["lineCount"] != "", m)

        cred.fill("1500000")
        page.wait_for_timeout(300)
        m = page.evaluate(MEASURE)
        check("balanced entry shows 'تراز است'", "تراز است" in m["status"], m["status"])
        check("tfoot totals are under the amount columns", m["foot"].get("debit") == "1,500,000", m["foot"])
        check("header / body / footer columns are aligned", not m["misaligned"], m["misaligned"])
        page.screenshot(path=f"{SHOTS}/acc-ux-filled.png")

        # --- save ----------------------------------------------------------
        page.locator('[data-field="description"]').fill("QA voucher " + str(int(time.time())))
        page.locator('.acc-toolbar [data-action="save"]').click()
        page.wait_for_url("**/Finance/Vouchers/Edit/**", timeout=20000)
        check("save creates voucher and switches to edit url", "/Edit/" in page.url, page.url)
        page.wait_for_selector('[data-readonly="documentNo"]', state="attached", timeout=15000)
        page.wait_for_timeout(1200)
        check("form still present after save", page.locator("#accountingDocument").count() == 1, page.url)
        doc_no = page.locator('[data-readonly="documentNo"]').input_value()
        check("server-assigned voucher number shown after save", bool(doc_no.strip()) and "جدید" not in doc_no, doc_no)
        status_badge = page.locator("[data-doc-status]")
        check("status badge appears after save", status_badge.count() == 1 and status_badge.is_visible(),
              status_badge.text_content() if status_badge.count() else None)
        page.screenshot(path=f"{SHOTS}/acc-ux-saved.png")
        check("no console/page errors", not errors, errors[:3])

        # The auto trailing row must stay empty: it must not echo the header description.
        rows_after_save = page.evaluate("""() => [...document.querySelectorAll('tr.dg-row:not(.dg-filler)')].map(tr => ({
            account: (tr.querySelector('td[data-col="account"] .acc-picker-input') || {}).value || '',
            desc: (tr.querySelector('td[data-col="description"] input') || {}).value || '',
            debit: (tr.querySelector('td[data-col="debit"] input') || {}).value || '',
            credit: (tr.querySelector('td[data-col="credit"] input') || {}).value || ''
        }))""")
        last = rows_after_save[-1] if rows_after_save else {}
        check("saved voucher keeps 2 real articles", sum(1 for r in rows_after_save if r["debit"] or r["credit"]) == 2, rows_after_save)
        check("auto trailing row is empty (no echoed header description)",
              last.get("account") == "" and last.get("desc") == "" and not last.get("debit") and not last.get("credit"), last)

        edit_url = page.url
        sep = "&" if "?" in edit_url else "?"

        # --- reopen: shell load of the edit URL (form renders in a tab iframe) ---
        page.goto(edit_url, wait_until="domcontentloaded", timeout=45000)
        page.wait_for_timeout(1500)
        if page.locator("#accountingDocument").count() == 0 and not any(
                _safe_has(fr) for fr in page.frames if fr is not page.main_frame):
            page.locator("input[name='Input.Email']").fill("admin")
            page.locator("input[name='Input.Password']").fill("admin")
            page.locator("#rahkaranLoginForm button[type=submit]").click()
            page.wait_for_timeout(3000)
        show_shell(page)
        t1 = form_target(page)
        t1.wait_for_selector("#accountingDocument", state="attached", timeout=20000)
        try:
            t1.wait_for_selector("tr.dg-row:not(.dg-filler)", timeout=20000)
        except Exception:
            pass
        t1.wait_for_timeout(800)
        m = t1.evaluate(MEASURE)
        check("reopened voucher shows its saved lines", m["rows"] >= 2, m["rows"])
        check("reopened voucher has a trailing blank row", m["rows"] >= 3, m["rows"])
        check("reopened voucher status is balanced", "تراز است" in m["status"], m["status"])
        # Where the form ended up is a fact about the shell, recorded (not asserted):
        # a bare /Edit/N is hosted in a tab iframe; /Edit/N?_tab=1 renders top-level.
        print("   reopened form rendered in:", "top document" if t1 is page else "tab iframe", flush=True)

        # --- cold open of the same voucher in a brand-new browser context ----
        ctx2 = browser.new_context(viewport={"width": 1440, "height": 900})
        page2 = ctx2.new_page()
        errors2 = []
        page2.on("pageerror", lambda e: errors2.append("pageerror: " + str(e)))
        page2.on("console", lambda m: errors2.append("console: " + m.text) if m.type == "error" else None)
        t2 = open_form(page2, edit_url + sep + "x=cold")
        try:
            t2.wait_for_selector("tr.dg-row:not(.dg-filler)", timeout=20000)
        except Exception:
            pass
        t2.wait_for_timeout(800)
        m2 = t2.evaluate(MEASURE)
        check("cold-opened voucher shows its saved lines", m2["rows"] >= 2, m2["rows"])
        check("cold-opened voucher has a trailing blank row", m2["rows"] >= 3, m2["rows"])
        check("no errors on cold open", not errors2, errors2[:3])
        ctx2.close()

        browser.close()

    failed = [r for r in RESULTS if not r[1]]
    print("\n===== SUMMARY ===== total=%d passed=%d failed=%d" % (len(RESULTS), len(RESULTS) - len(failed), len(failed)))
    for name, _, detail in failed:
        print("FAILED: %s -- %s" % (name, json.dumps(detail, ensure_ascii=False)[:400]))
    sys.exit(1 if failed else 0)


if __name__ == "__main__":
    run()
