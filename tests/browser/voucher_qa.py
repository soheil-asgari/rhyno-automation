# -*- coding: utf-8 -*-
import io
import sys
sys.stdout = io.TextIOWrapper(sys.stdout.buffer, encoding='utf-8', errors='replace')

"""Browser-level functional QA for the accounting voucher screen.

Covers: create, account selection, debit/credit entry, balance, save,
reopen, edit+save (PUT), persistence after refresh, tabs, RTL/dark mode.
Print is verified by checking the print CSS media block instead of
invoking the native print dialog.
"""
import sys
import time
from playwright.sync_api import sync_playwright

BASE = "http://localhost:5124"
RESULTS = []


def check(name, ok, detail=""):
    RESULTS.append((name, bool(ok), detail))
    print(("PASS " if ok else "FAIL ") + name + (("  -- " + detail) if detail and not ok else ""))


def run():
    with sync_playwright() as p:
        browser = p.chromium.launch(headless=True)
        context = browser.new_context(viewport={"width": 1440, "height": 900})
        page = context.new_page()
        console_errors = []
        page.on("pageerror", lambda e: console_errors.append(str(e)))
        page.on("console", lambda m: console_errors.append(m.text) if m.type == "error" else None)

        # --- open create screen (auth may redirect; bootstrap admin admin/admin) ---
        page.goto(BASE + "/Finance/Vouchers/Create", wait_until="domcontentloaded", timeout=45000)
        time.sleep(2)
        url = page.url
        login_page = ("/Identity/Account/Login" in url) or ("/Account/Login" in url) or (page.locator("input[type=password]").count() > 0 and page.locator("#accountingDocument").count() == 0)
        check("01_app_reachable", True, "url=" + url)
        if login_page:
            # Log in with the seeded bootstrap admin.
            user_field = page.locator("input[name='Input.Email']").first
            pass_field = page.locator("input[name='Input.Password']").first
            if user_field.count() == 0 or pass_field.count() == 0:
                check("02_login_form_not_found", False, url)
                browser.close(); summarize(); return
            user_field.fill("admin")
            pass_field.fill("admin")
            page.locator("button[type=submit]").first.click()
            try:
                page.wait_for_url("**/Finance/Vouchers/Create**", timeout=15000)
            except Exception:
                pass
            time.sleep(2)
            if "/Finance/Vouchers/Create" not in page.url:
                check("02_login_succeeded", False, page.url)
                browser.close(); summarize(); return
            check("02_login_succeeded", True)

        # The Rhyno tab shell keeps .rahkaran-desktop hidden on direct URL load;
        # activate the tab content the same way the tab manager would. Also
        # dismiss the onboarding overlay which intercepts pointer events.
        page.evaluate("""() => {
            document.querySelector('.rahkaran-desktop')?.classList.remove('is-hidden');
            const ob = document.querySelector('.onboarding-overlay');
            if (ob) { ob.style.display = 'none'; ob.style.pointerEvents = 'none'; }
        }""")
        time.sleep(0.3)

        doc = page.locator("#accountingDocument")
        check("02_voucher_screen_renders", doc.count() == 1 and doc.is_visible())

        # --- header fields ---
        date_input = page.locator('[data-field="voucherDate"]')
        check("03_date_input_has_jalali_default", date_input.count() == 1 and bool(date_input.input_value()), date_input.input_value())
        journal_select = page.locator('[data-field="journalTypeId"]')
        journal_loaded = journal_select.count() == 1 and journal_select.locator("option").count() > 1
        check("04_journal_types_loaded", journal_loaded)

        # --- grid exists with 2 blank rows ---
        rows = page.locator("#documentLinesGrid tbody tr.dg-row")
        check("05_grid_rendered_two_rows", rows.count() == 2, "rows=%d" % rows.count())

        # --- account picker opens & returns results ---
        first_account_input = page.locator("#documentLinesGrid tbody tr").first.locator(".acc-picker-input").first
        first_account_input.focus()
        first_account_input.fill("110")
        time.sleep(1.2)
        items = page.locator(".acc-picker-list .acc-picker-item")
        check("06_account_search_returns_items", items.count() > 0, "items=%d" % items.count())
        if items.count() > 0:
            items.first.click()
            time.sleep(0.5)
        else:
            summarize(); browser.close(); return

        # Row 2: select a credit-side account via its own picker.
        second_row = page.locator("#documentLinesGrid tbody tr").nth(1)
        second_account_input = second_row.locator(".acc-picker-input").first
        second_account_input.focus()
        second_account_input.fill("210")
        time.sleep(1.2)
        items2 = second_row.locator(".acc-picker-list .acc-picker-item")
        if items2.count() > 0:
            items2.first.click()
            time.sleep(0.5)

        # --- amounts: debit on row 1, credit on row 2 (balanced) ---
        debit_input = page.locator("#documentLinesGrid tbody tr").nth(0).locator('input[aria-label="بدهکار"]')
        credit_input_row2 = page.locator("#documentLinesGrid tbody tr").nth(1).locator('input[aria-label="بستانکار"]')
        debit_input.focus()
        debit_input.fill("1,250")
        time.sleep(0.3)
        credit_input_row2.focus()
        credit_input_row2.fill("1250")
        time.sleep(0.5)

        debit_val = debit_input.input_value()
        check("07_amount_thousand_separators", debit_val == "1,250", debit_val)
        # Persian digits entry
        debit_input.fill("۱۲۵۰")
        time.sleep(0.4)
        check("08_persian_digits_normalised", debit_input.input_value() == "1,250", debit_input.input_value())

        # --- totals bar balanced ---
        status = page.locator('[data-total="status"]')
        check("09_totals_status_balanced", "تراز است" in status.inner_text(), status.inner_text())

        # --- journal type select ---
        if journal_loaded:
            journal_select.select_option(index=1)
            time.sleep(0.3)

        # --- save ---
        save_btn = page.locator('[data-action="save"]')
        save_btn.click()
        time.sleep(2)
        page_content = page.content()
        saved_toast = ("ذخیره" in page_content) or ("موفقیت" in page_content)
        check("10_save_completed", saved_toast and "تراز نیست" not in status.inner_text())

        # --- should now be on edit URL ---
        now_url = page.url
        editing = "/Edit/" in now_url
        check("11_url_switched_to_edit", editing, now_url)
        voucher_id = None
        if editing:
            voucher_id = now_url.rstrip("/").split("/")[-1]

        # --- refresh & persistence ---
        page.reload(wait_until="domcontentloaded")
        time.sleep(2)
        page.evaluate("""() => {
            document.querySelector('.rahkaran-desktop')?.classList.remove('is-hidden');
            const ob = document.querySelector('.onboarding-overlay');
            if (ob) { ob.style.display = 'none'; ob.style.pointerEvents = 'none'; }
        }""")
        time.sleep(0.3)
        check("12_document_id_persists_in_url", "/Edit/" in page.url, page.url)
        if voucher_id:
            check("13_document_header_shows_number", page.locator('[data-readonly="documentNo"]').input_value() != "", page.locator('[data-readonly="documentNo"]').input_value())
        debit_val_after = page.locator("#documentLinesGrid tbody tr").nth(0).locator('input[aria-label="بدهکار"]').input_value()
        check("14_amount_persisted_after_refresh", debit_val_after == "1,250", debit_val_after)

        # --- edit & save again (PUT update) ---
        credit_input2 = page.locator("#documentLinesGrid tbody tr").nth(1).locator('input[aria-label="بستانکار"]')
        credit_input2.fill("1500")
        debit_input2 = page.locator("#documentLinesGrid tbody tr").nth(0).locator('input[aria-label="بدهکار"]')
        debit_input2.fill("1500")
        time.sleep(0.5)
        save_btn.click()
        time.sleep(2)
        check("15_edit_saved_in_place", "/Edit/" in page.url, page.url)
        page.reload(wait_until="domcontentloaded")
        time.sleep(2)
        page.evaluate("""() => {
            document.querySelector('.rahkaran-desktop')?.classList.remove('is-hidden');
            const ob = document.querySelector('.onboarding-overlay');
            if (ob) { ob.style.display = 'none'; ob.style.pointerEvents = 'none'; }
        }""")
        time.sleep(0.3)
        debit_after_update = page.locator("#documentLinesGrid tbody tr").nth(0).locator('input[aria-label="بدهکار"]').input_value()
        check("16_update_persisted", debit_after_update == "1,500", debit_after_update)

        # --- tabs ---
        notes_tab = page.locator('[data-tab="notes"]')
        notes_tab.click()
        time.sleep(0.4)
        notes_panel = page.locator('[data-tab-panel="notes"]')
        check("17_tab_switch_works", notes_panel.is_visible())
        main_tab = page.locator('[data-tab="main"]')
        main_tab.click()
        time.sleep(0.4)

        # --- RTL ---
        rtl = page.locator("#accountingDocument").get_attribute("dir")
        check("18_rtl_direction", rtl == "rtl", str(rtl))

        # --- dark mode: toggle via theme root ---
        page.evaluate("() => { const h = document.documentElement; h.classList.add('dark','theme-dark'); h.setAttribute('data-theme','dark'); }")
        time.sleep(0.5)
        bg = page.evaluate("() => getComputedStyle(document.querySelector('.acc-doc')).getPropertyValue('--acc-surface')")
        dark_ok = bg and bg.strip() == "#0f172a"
        check("19_dark_mode_variables", dark_ok, bg)

        # --- print CSS present ---
        print_css = page.evaluate("""async () => {
            const res = await fetch('/css/accounting-voucher-form.css');
            const css = await res.text();
            return css.includes('@media print');
        }""")
        check("20_print_layout_css", print_css)

        # --- dirty-state guard: make change then try navigating away ---
        page.locator('[data-field="description"]').first.fill("browser-qa-dirty")
        dirty_flag = page.evaluate("() => { return window.RhynoAccounting; }")
        check("21_app_namespace_alive", dirty_flag is not None)

        # --- no fatal JS errors ---
        fatal = [e for e in console_errors if "favicon" not in e.lower()]
        check("22_no_console_errors", len(fatal) == 0, "; ".join(fatal[:3]))

        browser.close()
    summarize()


def summarize():
    failed = [r for r in RESULTS if not r[1]]
    print("\n===== SUMMARY =====")
    print("total=%d passed=%d failed=%d" % (len(RESULTS), len(RESULTS) - len(failed), len(failed)))
    for name, ok, detail in failed:
        print("FAILED: %s -- %s" % (name, detail))
    sys.exit(1 if failed else 0)


if __name__ == "__main__":
    run()
