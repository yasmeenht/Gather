/* Shared helpers of the sign-in pages: form errors, notices, show password, and the pass beside the form. */
(function initializeGatherAuthentication() {
    'use strict';

    const pass = document.querySelector('#pass');
    const circles = [...pass.querySelectorAll('.passStub .circles i')];
    const reducedMotion = matchMedia('(prefers-reduced-motion: reduce)');

    function showFormError(message) {
        const errorMessage = document.querySelector('#authFormError');
        errorMessage.textContent = message;
        errorMessage.hidden = !message;
    }

    function clearFormError() {
        showFormError('');
    }

    // A one-time notice from the server (for example "a new code is on its way") shows as the usual toast.
    const notice = document.querySelector('[data-auth-notice]');
    if (notice && notice.dataset.authNotice && window.GatherPublic) window.GatherPublic.showToast(notice.dataset.authNotice);

    document.addEventListener('click', event => {
        const button = event.target.closest('[data-show-password]');
        if (!button) return;
        const input = button.parentElement.querySelector('input');
        const show = input.type === 'password';
        input.type = show ? 'text' : 'password';
        button.setAttribute('aria-pressed', String(show));
        button.setAttribute('aria-label', show ? 'Hide password' : 'Show password');
    });

    // The circles come closer with every completed field. They only know whether a field is filled, never what is in it,
    // and they meet only after the server has confirmed the sign-in.
    const fields = [...pass.querySelectorAll('[data-fills]')];
    const holder = pass.querySelector('[data-pass-holder]');
    const holderText = holder.textContent;
    function drawPass() {
        const filled = fields.filter(field => field.value && field.checkValidity()).length / (fields.length || 1);
        circles.forEach((circle, index) => circle.style.setProperty('--near', .72 * Math.max(0, Math.min(1, filled * 3 - index))));
        const name = pass.querySelector('[data-holder]');
        if (name) holder.textContent = name.value.trim().slice(0, 40) || holderText;
    }
    pass.addEventListener('input', drawPass);
    drawPass();

    function admit(next) {
        circles.forEach(circle => circle.style.removeProperty('--near'));
        pass.classList.add('admitted');
        const open = () => window.GatherMotion ? window.GatherMotion.navigate(next) : location.assign(next);
        if (reducedMotion.matches) open(); else setTimeout(open, 640);
    }

    /* Sends a sign-in form. The server answers with the address to open, or with the page and its message.
       Resolves to false when the person has to try again. */
    async function enter(form) {
        const button = form.querySelector('.btn');
        clearFormError();
        button.disabled = true;
        let message = 'That didn’t go through. Refresh the page and try again.';
        try {
            const response = await fetch(form.action, { method: 'POST', body: new FormData(form), headers: { 'X-Gather-Pass': '1' } });
            if (response.headers.get('content-type')?.includes('application/json')) {
                admit((await response.json()).next);
                return true;
            }
            const page = new DOMParser().parseFromString(await response.text(), 'text/html');
            message = page.querySelector('#authFormError')?.textContent.trim() || message;
        } catch {
            message = 'We can’t reach Gather. Check your connection and try again.';
        }
        button.disabled = false;
        showFormError(message);
        return false;
    }

    // Coming back with the Back button shows a whole pass again.
    addEventListener('pageshow', event => { if (event.persisted) location.reload(); });

    window.GatherAuth = { showFormError, clearFormError, enter, drawPass };
})();
