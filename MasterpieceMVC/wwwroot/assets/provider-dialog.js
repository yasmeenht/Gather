/* The details dialog of a partner or place.
   A button with data-provider-open="address" shows the partial view from that address in a <dialog>.
   This file only opens and closes it, switches tabs, filters the menu that is already there, and asks the
   server for the guide list again when a filter changes. */
(() => {
    'use strict';
    let returnFocus;
    let previousOverflow = null;

    function close() {
        const dialog = document.querySelector('.provider-dialog');
        dialog?.close();
        dialog?.remove();
        if (previousOverflow !== null) document.body.style.overflow = previousOverflow;
        previousOverflow = null;
        if (returnFocus?.isConnected) returnFocus.focus({ preventScroll: true });
    }

    async function open(button) {
        const response = await fetch(button.dataset.providerOpen, { headers: { 'X-Requested-With': 'XMLHttpRequest' } });
        if (!response.ok) return;
        const content = await response.text();
        // A button inside an open dialog disappears with it: then the focus goes back to where that dialog was opened.
        const before = returnFocus;
        close();
        returnFocus = button.isConnected ? button : before;
        const dialog = document.createElement('dialog');
        dialog.className = 'provider-dialog ' + (button.dataset.dialogClass || '');
        dialog.innerHTML = content;
        dialog.setAttribute('aria-labelledby', dialog.querySelector('h2').id);
        document.body.append(dialog);
        previousOverflow = document.body.style.overflow;
        document.body.style.overflow = 'hidden';
        dialog.addEventListener('cancel', event => { event.preventDefault(); close(); });
        dialog.addEventListener('click', event => {
            if (event.target === dialog || event.target.closest('[data-provider-close]')) close();
        });
        dialog.showModal();
        dialog.querySelector('[data-provider-close]').focus({ preventScroll: true });
    }

    function selectTab(button) {
        const dialog = button.closest('dialog');
        for (const tab of dialog.querySelectorAll('[role="tab"]')) {
            tab.setAttribute('aria-selected', String(tab === button));
            tab.tabIndex = tab === button ? 0 : -1;
        }
        const panel = button.getAttribute('aria-controls');
        for (const section of dialog.querySelectorAll('[role="tabpanel"]')) section.hidden = section.id !== panel;
        const footer = dialog.querySelector('.provider-dialog-footer');
        footer.hidden = panel === 'providerPanel-guides' || panel === 'providerPanel-sessions';
    }

    function filterMenu(dialog) {
        const text = dialog.querySelector('[data-provider-menu-search]').value.toLowerCase().trim();
        const category = dialog.querySelector('[data-provider-menu-category]').value;
        let shown = 0;
        for (const dish of dialog.querySelectorAll('.provider-dish')) {
            const words = dish.querySelector('h3').textContent + ' ' + dish.querySelector('h3 + p').textContent;
            dish.hidden = (category && dish.dataset.category !== category) || !words.toLowerCase().includes(text);
            if (!dish.hidden) shown++;
        }
        dialog.querySelector('[data-provider-menu-count]').textContent = shown + (shown === 1 ? ' menu item' : ' menu items');
        dialog.querySelector('[data-provider-menu-empty]').hidden = shown > 0;
    }

    // The tabs "Your preferences" and "Tour guides" above a planning form.
    function selectPlanningTab(button) {
        for (const tab of button.parentElement.querySelectorAll('[role="tab"]')) {
            tab.setAttribute('aria-selected', String(tab === button));
            tab.tabIndex = tab === button ? 0 : -1;
            document.getElementById(tab.getAttribute('aria-controls')).hidden = tab !== button;
        }
    }

    // Only the newest request counts, so a slow older answer cannot undo a later choice.
    let guideRequest = 0;

    async function filterGuides(form) {
        const list = form.closest('[data-guide-list]').parentElement;
        const request = ++guideRequest;
        const response = await fetch(form.action + '?' + new URLSearchParams(new FormData(form)));
        const html = response.ok ? await response.text() : null;
        const current = list.querySelector('[data-guide-list]');
        if (html && current && request === guideRequest) current.outerHTML = html;
    }

    document.addEventListener('click', event => {
        const button = event.target.closest('[data-provider-open]');
        if (button) { event.preventDefault(); open(button); }
        const tab = event.target.closest('.provider-detail-tabs [role="tab"]');
        if (tab) selectTab(tab);
        const planningTab = event.target.closest('.provider-context-tabs [role="tab"]');
        if (planningTab) selectPlanningTab(planningTab);
    });
    document.addEventListener('input', event => {
        if (event.target.matches('[data-provider-menu-search],[data-provider-menu-category]')) filterMenu(event.target.closest('dialog'));
    });
    document.addEventListener('change', event => {
        const form = event.target.closest('[data-guide-filters]');
        if (form) filterGuides(form);
    });
    document.addEventListener('keydown', event => {
        // A photo is a button too: Enter and Space open it.
        if (event.target.matches('.ph[data-provider-open]') && ['Enter', ' '].includes(event.key)) {
            event.preventDefault();
            event.target.click();
            return;
        }
        const tab = event.target.closest('.provider-detail-tabs [role="tab"], .provider-context-tabs [role="tab"]');
        if (!tab || !['ArrowLeft', 'ArrowRight', 'Home', 'End'].includes(event.key)) return;
        event.preventDefault();
        const tabs = [...tab.parentElement.querySelectorAll('[role="tab"]')];
        const step = event.key === 'ArrowRight' ? 1 : -1;
        const next = event.key === 'Home' ? 0 : event.key === 'End' ? tabs.length - 1
            : (tabs.indexOf(tab) + step + tabs.length) % tabs.length;
        tabs[next].click();
        tabs[next].focus();
    });
})();
