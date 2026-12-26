/* Sends <form data-swap="#app"> without a full page load.
   The server handles it like every other MVC form: it validates, saves and redirects, or shows the form again.
   This file then takes the element named in data-swap from the answer and puts it in the place of the old one.
   A form with method="get" (a filter, "check again") works the same and also updates the address.
   A form inside a dialog also has data-swap-page: when it is done, the dialog closes and that part of the page is replaced.
   A button can do the same for a form that is otherwise an ordinary one: data-swap and formaction on the button.
   A form with data-swap-address also shows the new address in the browser, so Back works (a form in steps).
   A form or button with data-confirm="title" first asks "are you sure?".
   An element with data-load="address" is replaced by the partial view from that address after the page has opened.
   Without JavaScript the same forms are ordinary forms. */
(() => {
    'use strict';
    const problems = {
        400: 'That didn’t go through. Refresh the page and try again.',
        403: 'You don’t have permission to do that.',
        404: 'We couldn’t find that. It may have been removed.',
        429: 'You’ve done that a lot in a short time. Please wait a while, then try again.'
    };

    function toast(message, confetti = 0) {
        document.querySelectorAll('.toast').forEach(old => old.remove());
        const note = document.createElement('div');
        note.className = 'toast';
        note.role = 'status';
        note.textContent = message;
        document.body.append(note);
        setTimeout(() => note.remove(), 3000);
        if (confetti) window.GatherMotion?.confetti(confetti);
    }

    // A message that came with the page (TempData) becomes a toast that disappears by itself.
    function showPageMessage() {
        const message = document.querySelector('main .toast');
        if (message) toast(message.textContent, Number(message.dataset.confetti));
        const place = document.querySelector('[data-scroll-here]:not([data-scroll-here=""])');
        if (place?.dataset.scrollHere === 'top') { window.scrollTo({ top: 0, behavior: 'instant' }); return; }
        (place?.closest('details') || place)?.scrollIntoView({ block: place.dataset.scrollHere });
    }

    // Slow or optional parts (for example an AI note) come after the page. Without an answer nothing is shown.
    function loadParts() {
        document.querySelectorAll('[data-load]').forEach(async part => {
            const address = part.dataset.load;
            part.removeAttribute('data-load');
            try {
                const response = await fetch(address, { headers: { 'X-Requested-With': 'XMLHttpRequest' } });
                if (response.status === 200) part.outerHTML = await response.text(); else part.remove();
            } catch { part.remove(); }
        });
    }

    function request(form, submitter) {
        const headers = { 'X-Requested-With': 'XMLHttpRequest' };
        const data = new FormData(form, submitter);
        const action = submitter?.hasAttribute('formaction') ? submitter.formAction : form.action;
        if (form.method === 'post') return fetch(action, { method: 'POST', body: data, headers });
        const address = new URL(form.action);
        for (const [name, value] of data) if (value) address.searchParams.set(name, value);
        history.replaceState(null, '', address);
        return fetch(address, { headers });
    }

    async function send(form, submitter) {
        let target = submitter?.dataset.swap || form.dataset.swap;
        // Read now: a disabled button loses the focus.
        const focused = document.activeElement.id;
        const response = await request(form, submitter);
        if (response.status === 401) {
            location.assign('/Account/Login?returnUrl=' + encodeURIComponent(location.pathname + location.search));
            return;
        }
        if (!response.ok) {
            toast(problems[response.status] || 'Something went wrong on our side. Please try again.');
            return;
        }
        // 204: saved, and there is nothing to show. The dialog closes and the page brings its own parts up to date.
        if (response.status === 204) {
            form.closest('dialog').querySelector('[data-provider-close]').click();
            document.dispatchEvent(new CustomEvent('gather:updated', { detail: { element: form } }));
            return;
        }
        // The action finished on another page: go there with the usual page transition.
        if (response.redirected && new URL(response.url).pathname !== location.pathname) {
            window.GatherMotion.navigate(response.url);
            return;
        }
        if ('swapAddress' in form.dataset && response.url !== location.href) history.pushState(null, '', response.url);
        const answer = new DOMParser().parseFromString(await response.text(), 'text/html');
        if (form.dataset.swapPage && !answer.querySelector(target)) {
            target = form.dataset.swapPage;
            window.gatherCloseDialog();
        }
        const fresh = answer.querySelector(target);
        const old = document.querySelector(target);
        if (!fresh || !old) { location.reload(); return; }
        old.replaceWith(fresh);
        if (focused) document.getElementById(focused)?.focus();
        fresh.querySelector('[autofocus]')?.focus({ preventScroll: true });
        document.dispatchEvent(new CustomEvent('gather:updated', { detail: { element: fresh } }));
        showPageMessage();
        loadParts();
    }

    document.addEventListener('submit', async event => {
        const form = event.target;
        if (!(form.dataset.swap || event.submitter?.dataset.swap) || event.defaultPrevented) return;
        event.preventDefault();
        if (form.dataset.sending) return;
        const ask = event.submitter?.dataset.confirm ? event.submitter.dataset : form.dataset;
        if (ask.confirm && !await window.gatherConfirm({
            title: ask.confirm, text: ask.confirmText, confirm: ask.confirmYes, keep: ask.confirmKeep
        })) return;
        form.dataset.sending = 'true';
        const buttons = [...form.querySelectorAll('button')].filter(button => !button.disabled);
        const sending = send(form, event.submitter);
        buttons.forEach(button => { button.disabled = true; });
        try {
            await sending;
        } catch {
            toast('You seem to be offline. Check your connection and try again.');
        } finally {
            delete form.dataset.sending;
            buttons.forEach(button => { button.disabled = false; });
        }
    });

    // A button that only explains why something is not possible yet.
    document.addEventListener('click', event => {
        const button = event.target.closest('[data-say]');
        if (button) toast(button.dataset.say);
    });

    window.gatherToast = toast;
    showPageMessage();
    loadParts();
})();
