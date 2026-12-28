/* The partner workspace. Razor draws every tab and every change is a form; gather-forms.js sends the forms.
   This file only helps: it saves the profile while the partner types, switches the profile panels and filters the menu. */
(() => {
    'use strict';
    const hub = window.gatherHub;
    let saving = null;     // the running save of a data-autosave form
    const refused = new Set();     // autosave forms whose last save the server refused
    let panel = 0;         // the open panel of the profile

    // ---------- save a changed field at once (forms with data-autosave) ----------
    async function save(form) {
        const response = await fetch(form.action, {
            method: 'POST', body: new FormData(form), headers: { 'X-Requested-With': 'XMLHttpRequest' }
        });
        if (response.status === 401) { location.reload(); return; }
        if (!response.ok) { hub.toast('That didn’t go through. Refresh the page and try again.'); return; }
        // The server only sends a message when it refused the change.
        const page = new DOMParser().parseFromString(await response.text(), 'text/html');
        refused[page.querySelector('[data-page-toast]')?.textContent.trim() ? 'add' : 'delete'](form.id);
        hub.showPageToast(page);
    }

    document.addEventListener('change', event => {
        const form = event.target.form;
        if (!form?.matches('[data-autosave]') || !form.checkValidity()) return;
        const mine = (saving || Promise.resolve()).then(() => save(form))
            .catch(() => hub.toast('You seem to be offline. Check your connection and try again.'))
            .finally(() => { if (saving === mine) saving = null; });
        saving = mine;
    });

    // "Continue" in the setup draws the next step from saved values, so it first makes sure that nothing on this page is unsaved.
    function unsaved() {
        const forms = [...document.querySelectorAll('form[data-autosave]')];
        const invalid = forms.find(form => !form.checkValidity());
        if (invalid) { invalid.reportValidity(); return true; }
        if (!forms.some(form => refused.has(form.id))) return false;
        hub.toast('One of your changes was not accepted. Correct it to continue.');
        return true;
    }
    document.addEventListener('submit', event => {
        if (saving || !event.target.matches('.setup-footer') || event.submitter?.value === 'back' || !unsaved()) return;
        event.preventDefault();
        event.stopImmediatePropagation();
    }, true);

    // Another form or link waits until the last field is saved.
    document.addEventListener('submit', event => {
        if (!saving) return;
        event.preventDefault();
        event.stopImmediatePropagation();
        const { target, submitter } = event;
        saving.then(() => target.requestSubmit(submitter));
    }, true);
    document.addEventListener('click', event => {
        const link = event.target.closest('.h-ws a[href]');
        if (!saving || !link || link.target) return;
        event.preventDefault();
        saving.then(() => location.assign(link.href));
    });

    // A choice that filters a list sends its form at once.
    document.addEventListener('change', event => { if (event.target.matches('[data-submit]')) event.target.form.requestSubmit(); });

    // ---------- profile panels ----------
    function showPanel(number, animate) {
        const buttons = [...document.querySelectorAll('[data-profile-section]')];
        if (!buttons.length) return;
        panel = Math.min(number, buttons.length - 1);
        buttons.forEach((button, index) => {
            const section = document.getElementById(button.getAttribute('aria-controls'));
            button.setAttribute('aria-pressed', String(index === panel));
            section.hidden = index !== panel;
            if (animate && index === panel && !matchMedia('(prefers-reduced-motion: reduce)').matches)
                section.animate([{ opacity: .75 }, { opacity: 1 }], { duration: 180, easing: 'ease-out' });
        });
    }

    // ---------- opening hours ----------
    function showDay(row) {
        const open = row.querySelector('[data-day-open]').checked;
        row.classList.toggle('closed', !open);
        row.querySelector('[data-day-label]').textContent = open ? 'Open' : 'Closed';
        row.querySelectorAll('input[type="time"]').forEach(field => { field.disabled = !open; });
    }

    // "first" copies Sunday, "open" the first open day with times.
    function copyHours(from) {
        const days = [...document.querySelectorAll('.h-hour')];
        const times = day => [...day.querySelectorAll('input[type="time"]')].map(field => field.value);
        const open = days.filter(day => day.querySelector('[data-day-open]').checked);
        const source = from === 'first' ? days[0] : open.find(day => times(day)[0] && times(day)[1]);
        if (!source) { hub.toast('Choose opening and closing times for one day first.'); return; }
        const values = times(source);
        // One open day in a week that is still empty: the partner means every day.
        const everyDay = from !== 'first' && open.length === 1;
        if (everyDay) days.forEach(day => { day.querySelector('[data-day-open]').checked = true; showDay(day); });
        for (const day of everyDay ? days : open) day.querySelectorAll('input[type="time"]').forEach((field, index) => { field.value = values[index]; });
        document.querySelector('.h-hour input').dispatchEvent(new Event('change', { bubbles: true }));
        hub.toast(everyDay ? 'Hours copied to every day. Untick the days you are closed.' : 'Hours copied.');
    }

    document.addEventListener('change', event => {
        if (event.target.matches('[data-send-on-change]')) event.target.form.requestSubmit();
    });
    document.addEventListener('input', event => {
        if (event.target.matches('[data-day-open]')) showDay(event.target.closest('.h-hour'));
        if (event.target.matches('[data-menu-find]')) filterMenu();
    });

    // ---------- find a dish ----------
    let query = '';
    function filterMenu() {
        const field = document.querySelector('[data-menu-find]');
        if (!field) return;
        query = field.value.toLowerCase();
        const rows = [...document.querySelectorAll('.menu-row')];
        rows.forEach(row => { row.hidden = !row.dataset.search.toLowerCase().includes(query); });
        document.querySelector('[data-menu-empty]').hidden = rows.some(row => !row.hidden);
    }

    document.addEventListener('click', event => {
        const button = event.target.closest('[data-profile-section],[data-copy-hours],[data-hub-toast]');
        if (!button) return;
        if (button.dataset.profileSection) showPanel(Number(button.dataset.profileSection), true);
        if (button.dataset.copyHours) copyHours(button.dataset.copyHours);
        if (button.dataset.hubToast) hub.toast(button.dataset.hubToast);
    });

    // After a save the page part is new: open the same panel and keep the typed search.
    document.addEventListener('gather:updated', () => {
        refused.clear();
        document.querySelector('.h-ws-main')?.classList.remove('enter');
        showPanel(panel, false);
        const field = document.querySelector('[data-menu-find]');
        if (field && query) { field.value = query; filterMenu(); }
    });

    // A notification links to the conversation of one request.
    const waiting = document.querySelector('[data-open-dialog]');
    if (waiting) hub.open(waiting.dataset.openDialog);
})();
