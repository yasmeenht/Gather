/* Shared by every partner page: messages, dialogs, the check of required fields, and the moving landing page.
   Razor draws the pages and the dialogs. gather-forms.js sends the forms (data-swap="#hub"). */
(() => {
    'use strict';
    const host = document.querySelector('#modalHost');
    const calm = matchMedia('(prefers-reduced-motion: reduce)').matches;
    let answer; // the open "are you sure?" question
    let opener, release;

    // gather-forms.js uses this when a form ends on another page.
    window.GatherMotion ??= { navigate: address => location.assign(address) };

    // ---------- messages ----------
    function toast(message, link) {
        const note = document.createElement('div');
        note.className = 'h-toast';
        note.textContent = message;
        if (link) {
            const anchor = document.createElement('a');
            anchor.href = link;
            anchor.textContent = 'Subscription';
            note.append(' ', anchor);
        }
        document.querySelector('#toastHost').append(note);
        setTimeout(() => note.remove(), 3500);
    }

    function showPageToast(root = document) {
        const message = root.querySelector('[data-page-toast]');
        if (message) toast(message.textContent, message.dataset.link);
        message?.remove();
    }

    // ---------- dialogs ----------
    function show(html) {
        // A filter inside the dialog draws it again: the button that opened the first one stays the way back.
        if (!host.firstElementChild) opener = document.activeElement;
        release = null;
        host.innerHTML = '<div class="h-scrim" data-ui="bg"><div class="h-modal" role="dialog" aria-modal="true">' + html + '</div></div>';
    }

    function close() {
        host.innerHTML = '';
        answer?.(false);
        answer = null;
        release?.();
        release = null;
    }

    // After the texts and the first field are ready.
    function hold() {
        const box = host.querySelector('[role="dialog"]');
        if (box) release = gatherDialog.hold(box, opener);
    }

    // A button with data-hub-dialog="address" opens the partial view from that address.
    async function open(address) {
        const response = await fetch(address, { headers: { 'X-Requested-With': 'XMLHttpRequest' } });
        if (response.status === 401) { location.reload(); return; }
        if (!response.ok) {
            const reason = response.headers.get('Content-Type')?.startsWith('text/plain') ? await response.text() : '';
            toast(reason || 'That didn’t open. Reload the page and try again.');
            return;
        }
        show(await response.text());
        host.querySelector('form input:not([type=hidden]),form textarea,form select')?.focus();
        hold();
        host.dispatchEvent(new CustomEvent('hub:dialog', { bubbles: true }));
    }

    // gather-forms.js asks this before it sends a form with data-confirm.
    window.gatherConfirm = ({ title, text, confirm }) => new Promise(resolve => {
        show('<div class="h-modal-head" style="background:#d6361b"><h2></h2></div><div class="h-modal-body"><p></p>' +
            '<div class="h-actions"><button class="btn ghost" data-ui="close">Keep it</button><button class="btn danger" data-ui="yes"></button></div></div>');
        host.querySelector('h2').textContent = title;
        host.querySelector('p').textContent = text;
        host.querySelector('[data-ui="yes"]').textContent = confirm;
        answer = resolve;
        hold();
    });

    host.addEventListener('click', event => {
        const action = event.target.closest('[data-ui]')?.dataset.ui;
        if (action === 'yes') { answer(true); answer = null; close(); }
        if (action === 'close' || event.target.matches('[data-ui="bg"]')) close();
    });
    document.addEventListener('click', event => {
        const button = event.target.closest('[data-hub-dialog]');
        if (button) open(button.dataset.hubDialog);
    });
    // The filters of the organizer directory show the same dialog again.
    host.addEventListener('change', event => {
        const form = event.target.closest('form[data-dialog-filter]');
        if (form) open(form.action + '?' + new URLSearchParams(new FormData(form)));
    });
    document.addEventListener('keydown', event => {
        if (event.key === 'Escape' && host.firstElementChild) close();
    });

    // The browser's own rules (required, min, type) mark a field red. The server checks everything again.
    host.addEventListener('submit', event => {
        const wrong = [...event.target.elements].filter(field => field.willValidate && !field.validity.valid && !field.validity.stepMismatch);
        for (const field of event.target.elements) if (field.willValidate) field.setAttribute('aria-invalid', String(wrong.includes(field)));
        wrong.forEach(field => field.closest('.field')?.classList.add('bad'));
        wrong[0]?.focus();
        if (wrong.length) event.preventDefault();
    });

    document.addEventListener('gather:updated', () => {
        showPageToast();
        if (!document.querySelector('#hub').dataset.keepDialog) close();
    });

    // ---------- the landing page moves in while it is scrolled ----------
    if (!calm) {
        const observer = new IntersectionObserver(entries => {
            for (const { isIntersecting, target } of entries) {
                if (!isIntersecting) continue;
                observer.unobserve(target);
                target.animate([{ translate: '0 12px' }, { translate: '0 0' }], { duration: 420, easing: 'cubic-bezier(.2,.65,.25,1)' });
            }
        }, { rootMargin: '0px 0px 80px 0px' });
        document.querySelectorAll('.partner-hero-copy,.partner-steps > li,.partner-tool-grid > article').forEach(part => observer.observe(part));
    }

    window.gatherHub = { toast, open, show, hold, close, showPageToast };
    showPageToast();
    // A dialog the server already drew into the page.
    hold();
})();
