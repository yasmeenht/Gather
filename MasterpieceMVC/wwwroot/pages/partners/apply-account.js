/* The account inside step 1 of the partner application, only for somebody who is not signed in (Views/Partners/Apply.cshtml).
   "Continue" first emails a code or logs in. The next step opens when the server has signed the applicant in. */
(() => {
    'use strict';
    const form = document.querySelector('#applyForm'), you = form.querySelector('[data-you]'), box = form.querySelector('[data-account]');
    if (!box) return;
    const codeStep = form.querySelector('[data-code-step]'), code = form.querySelector('#applyCode'), password = form.querySelector('#applyPassword');
    const errors = { you: you.querySelector('[data-account-error]'), code: codeStep.querySelector('[data-account-error]') };
    const next = form.querySelector('[data-nav="next"]');
    let member = false, waiting = false, done = false, sentTo = '';

    const value = name => form.elements['Form.' + name].value.trim();
    const say = (place, text) => { errors[place].textContent = text; errors[place].hidden = !text; };

    async function post(action, fields) {
        const body = new URLSearchParams({ ...fields, email: value('Email'), type: value('TypeId'),
            __RequestVerificationToken: form.elements.__RequestVerificationToken.value });
        try {
            const response = await fetch(box.dataset.account + '/' + action, { method: 'POST', body, headers: { 'X-Requested-With': 'XMLHttpRequest' } });
            const answer = await response.json().catch(() => ({}));
            return response.ok ? answer : { error: answer.error || 'That didn’t go through. Refresh the page and try again.' };
        } catch { return { error: 'You seem to be offline. Check your connection and try again.' }; }
    }

    function showCode(show) {
        waiting = show;
        you.hidden = show;
        codeStep.hidden = !show;
        next.textContent = show ? 'Confirm my email' : 'Continue';
        say('you', '');
        say('code', '');
        code.value = '';
        codeStep.querySelector('[data-code-email]').textContent = value('Email');
        (show ? code : form.elements['Form.Email']).focus();
    }

    function useAccount(existing) {
        member = existing;
        box.querySelectorAll('[data-for]').forEach(part => { part.hidden = (part.dataset.for === 'member') !== existing; });
        password.dataset.required = existing ? 'filled' : 'password';
        password.autocomplete = existing ? 'current-password' : 'new-password';
        password.value = '';
        password.closest('.field').classList.remove('bad');
        say('you', '');
    }

    function signedIn(answer) {
        if (answer.next) { location.assign(answer.next); return false; }
        document.querySelectorAll('input[name="__RequestVerificationToken"]').forEach(input => { input.value = answer.token; });
        done = true;
        if (waiting) showCode(false);
        const email = value('Email'), note = document.createElement('p');
        note.className = 'h-private';
        note.textContent = 'Signed in as ' + email + '. Your application is saved to this account.';
        box.replaceWith(note);
        codeStep.remove();
        return true;
    }

    /* true: step 2 may open */
    async function proceed() {
        if (done) return true;
        if (waiting) {
            const digits = code.value.replace(/\D/g, ''), wrong = digits.length !== 6;
            code.closest('.field').classList.toggle('bad', wrong);
            if (wrong) { code.focus(); return false; }
            const answer = await post('Verify', { digits, fullName: value('Owner'), password: password.value });
            if (!answer.error) return signedIn(answer);
            say('code', answer.error);
            code.focus();
            return false;
        }
        // The code for this email is still good, for example after a look back at the first fields.
        if (!member && sentTo === value('Email')) { showCode(true); return false; }
        const answer = member ? await post('LogIn', { password: password.value })
            : await post('Start', { fullName: value('Owner'), password: password.value, confirmPassword: password.value });
        if (answer.error) { say('you', answer.error); return false; }
        if (member) return signedIn(answer);
        sentTo = value('Email');
        showCode(true);
        return false;
    }

    form.addEventListener('click', async event => {
        const button = event.target.closest('[data-account-do]');
        if (!button) return;
        const what = button.dataset.accountDo;
        if (what === 'member' || what === 'new') { if (waiting) showCode(false); useAccount(what === 'member'); password.focus(); }
        if (what === 'edit') showCode(false);
        if (what === 'resend') {
            button.disabled = true;
            const answer = await post('Resend', {});
            gatherHub.toast(answer.message || answer.error);
            button.disabled = false;
        }
    });

    // While new sign-ups are closed, only an existing account can apply.
    if (box.dataset.signups === 'closed') {
        useAccount(true);
        form.querySelectorAll('[data-account-do="new"]').forEach(button => { button.closest('span').hidden = false; button.remove(); });
    }

    window.gatherApplyAccount = { proceed };
})();
