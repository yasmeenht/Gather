/* Sends <form data-swap="#app"> without a full page load.
   The server handles it like every other MVC form: it validates, saves and redirects, or shows the form again.
   This file then takes the element named in data-swap from the answer and puts it in the place of the old one.
   Without JavaScript the same form is an ordinary post. */
(() => {
    'use strict';
    const problems = {
        400: 'That didn’t go through. Refresh the page and try again.',
        403: 'You don’t have permission to do that.',
        404: 'We couldn’t find that. It may have been removed.',
        429: 'You’ve done that a lot in a short time. Please wait a while, then try again.'
    };

    function toast(message, confetti = 0) {
        document.querySelector('.toast')?.remove();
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
        document.querySelector('[data-scroll-here]')?.scrollIntoView({ block: 'center' });
    }

    async function send(form, submitter) {
        const target = form.dataset.swap;
        const response = await fetch(form.action, {
            method: 'POST', body: new FormData(form, submitter), headers: { 'X-Requested-With': 'XMLHttpRequest' }
        });
        if (response.status === 401) {
            location.assign('/pages/login/login.html?returnUrl=' + encodeURIComponent(location.pathname + location.search));
            return;
        }
        if (!response.ok) {
            toast(problems[response.status] || 'Something went wrong on our side. Please try again.');
            return;
        }
        // The action finished on another page: go there with the usual page transition.
        if (response.redirected && new URL(response.url).pathname !== location.pathname) {
            window.GatherMotion.navigate(response.url);
            return;
        }
        const answer = new DOMParser().parseFromString(await response.text(), 'text/html');
        const fresh = answer.querySelector(target);
        const old = document.querySelector(target);
        if (!fresh || !old) { location.reload(); return; }
        old.replaceWith(fresh);
        document.dispatchEvent(new CustomEvent('gather:updated', { detail: { element: fresh } }));
        showPageMessage();
    }

    document.addEventListener('submit', async event => {
        const form = event.target;
        if (!form.matches('form[data-swap]') || event.defaultPrevented) return;
        event.preventDefault();
        if (form.dataset.sending) return;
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

    window.gatherToast = toast;
    showPageMessage();
})();
