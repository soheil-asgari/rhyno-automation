/**
 * Rhyno ERP — JalaliDatePicker
 *
 * Lightweight dependency-free Shamsi calendar popover. Attaches to a text
 * input that holds a `YYYY/MM/DD` Jalali value and writes back the picked
 * date in the same format.
 */
(function (root) {
    'use strict';

    var Utils = root.RhynoAccounting.Utils;

    var WEEKDAYS = ['ش', 'ی', 'د', 'س', 'چ', 'پ', 'ج'];

    function daysInMonth(jy, jm) {
        if (jm <= 6) return 31;
        if (jm <= 11) return 30;
        // Esfand: leap year when (25 * jy + 11) % 33 < 8 — good approximation
        return ((25 * jy + 11) % 33) < 8 ? 30 : 29;
    }

    /** 0 = Saturday … 6 = Friday */
    function weekdayOf(jy, jm, jd) {
        var g = Utils.toGregorian(jy, jm, jd);
        var d = new Date(g.year, g.month - 1, g.day).getDay(); // 0 = Sunday
        return (d + 1) % 7;
    }

    function attachDatePicker(input, options) {
        options = options || {};
        var onChange = options.onChange || function () {};

        var pop = document.createElement('div');
        pop.className = 'acc-datepicker';
        pop.hidden = true;
        document.body.appendChild(pop);

        var view = null;

        function currentValue() {
            return Utils.parseJalali(input.value) || Utils.parseJalali(Utils.todayJalali());
        }

        function render() {
            var today = Utils.parseJalali(Utils.todayJalali());
            if (!view) view = currentValue();
            var selected = Utils.parseJalali(input.value);

            var firstWeekday = weekdayOf(view.year, view.month, 1);
            var total = daysInMonth(view.year, view.month);

            var cells = '';
            for (var i = 0; i < firstWeekday; i++) cells += '<span class="acc-dp-day is-empty"></span>';
            for (var d = 1; d <= total; d++) {
                var isSel = selected && selected.year === view.year && selected.month === view.month && selected.day === d;
                var isToday = today.year === view.year && today.month === view.month && today.day === d;
                cells += '<button type="button" class="acc-dp-day' + (isSel ? ' is-selected' : '') + (isToday ? ' is-today' : '') +
                    '" data-day="' + d + '">' + Utils.toPersianDigits(d) + '</button>';
            }

            pop.innerHTML =
                '<div class="acc-dp-head">' +
                '  <button type="button" class="acc-dp-nav" data-nav="prev-year" aria-label="سال قبل">«</button>' +
                '  <button type="button" class="acc-dp-nav" data-nav="prev-month" aria-label="ماه قبل">‹</button>' +
                '  <span class="acc-dp-title">' + Utils.jalaliMonthName(view.month) + ' ' + Utils.toPersianDigits(view.year) + '</span>' +
                '  <button type="button" class="acc-dp-nav" data-nav="next-month" aria-label="ماه بعد">›</button>' +
                '  <button type="button" class="acc-dp-nav" data-nav="next-year" aria-label="سال بعد">»</button>' +
                '</div>' +
                '<div class="acc-dp-weekdays">' + WEEKDAYS.map(function (w) {
                    return '<span>' + w + '</span>';
                }).join('') + '</div>' +
                '<div class="acc-dp-grid">' + cells + '</div>' +
                '<div class="acc-dp-foot">' +
                '  <button type="button" class="acc-dp-today">امروز</button>' +
                '  <button type="button" class="acc-dp-clear">پاک کردن</button>' +
                '</div>';
        }

        function position() {
            var rect = input.getBoundingClientRect();
            pop.style.top = (rect.bottom + window.scrollY + 4) + 'px';
            pop.style.left = Math.max(8, Math.min(rect.left + window.scrollX, window.innerWidth - 300)) + 'px';
        }

        function open() {
            view = currentValue();
            render();
            position();
            pop.hidden = false;
            input.setAttribute('aria-expanded', 'true');
        }

        function close() {
            pop.hidden = true;
            input.setAttribute('aria-expanded', 'false');
        }

        function commit(value) {
            input.value = value;
            input.dispatchEvent(new Event('input', { bubbles: true }));
            input.dispatchEvent(new Event('change', { bubbles: true }));
            onChange(value);
            close();
        }

        pop.addEventListener('click', function (e) {
            var nav = e.target.closest('[data-nav]');
            if (nav) {
                var kind = nav.getAttribute('data-nav');
                if (kind === 'prev-year') view.year--;
                else if (kind === 'next-year') view.year++;
                else if (kind === 'prev-month') { view.month--; if (view.month < 1) { view.month = 12; view.year--; } }
                else if (kind === 'next-month') { view.month++; if (view.month > 12) { view.month = 1; view.year++; } }
                render();
                return;
            }
            var dayBtn = e.target.closest('[data-day]');
            if (dayBtn) {
                var day = Number(dayBtn.getAttribute('data-day'));
                commit(Utils.formatJalali(view.year + '/' + view.month + '/' + day));
                return;
            }
            if (e.target.closest('.acc-dp-today')) { commit(Utils.todayJalali()); return; }
            if (e.target.closest('.acc-dp-clear')) { commit(''); return; }
        });

        input.addEventListener('focus', open);
        input.addEventListener('click', function () { if (pop.hidden) open(); });

        input.addEventListener('keydown', function (e) {
            if (e.key === 'Escape') close();
            if (e.key === 'ArrowDown' && pop.hidden) { e.preventDefault(); open(); }
        });

        document.addEventListener('mousedown', function onDocDown(e) {
            if (!pop.hidden && !pop.contains(e.target) && e.target !== input) close();
        });

        return {
            open: open,
            close: close,
            destroy: function () { pop.remove(); }
        };
    }

    root.RhynoAccounting = root.RhynoAccounting || {};
    root.RhynoAccounting.attachDatePicker = attachDatePicker;
})(typeof window !== 'undefined' ? window : globalThis);
