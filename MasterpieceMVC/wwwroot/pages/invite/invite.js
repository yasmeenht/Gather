/* Invite page: filter the contacts while typing, and copy the invite link, and send the forms
   (invite, cancel, remove) without a page load. Without JavaScript they are ordinary forms. */
(() => {
    'use strict';
    const few = 8;
    let typed = '', all = false;

    // The room exists now, so the draft of the create form is no longer needed.
    window.GatherPreviewState?.removeItem('gather.create.draft.v2');

    function announce(text) {
        const message = document.querySelector('#inviteMessage');
        message.textContent = text;
        message.classList.remove('error');
    }

    function filterContacts() {
        const rows = [...document.querySelectorAll('.contact')];
        const search = typed.trim().toLowerCase();
        let shown = 0;
        // A long list starts short. Typing searches all of it.
        rows.forEach(row => {
            const found = row.dataset.name.includes(search) && (search || all || shown < few);
            if (found) shown++;
            row.style.display = found ? '' : 'none';
        });
        const more = document.querySelector('#inviteAll');
        if (more) more.hidden = all || search !== '' || rows.length <= few;
        const nothing = document.querySelector('#inviteNoMatch');
        if (nothing) nothing.hidden = rows.some(row => row.style.display !== 'none');
    }

    document.addEventListener('input', event => {
        if (event.target.id !== 'inviteSearch') return;
        typed = event.target.value;
        announce('');
        filterContacts();
    });

    filterContacts();

    document.addEventListener('click', async event => {
        if (event.target.closest('#inviteAll')) { all = true; filterContacts(); return; }
        if (!event.target.closest('#inviteCopy')) return;
        const input = document.querySelector('#inviteLink');
        try {
            await navigator.clipboard.writeText(input.value);
            announce('Invite link copied.');
        } catch {
            input.focus();
            input.select();
            announce('The link is selected. Press Ctrl+C to copy it.');
        }
    });

    /* ---------- the forms ---------- */
    // One after the other: each answer shows the list as it is after that change.
    let last = Promise.resolve();

    async function send(form, data, button) {
        const response = await fetch(form.action, { method: 'POST', body: data, headers: { 'X-Requested-With': 'XMLHttpRequest' } });
        if (response.status === 401) {
            location.assign('/Account/Login?returnUrl=' + encodeURIComponent(location.pathname));
            return;
        }
        if (!response.ok) throw new Error(response.status === 429
            ? 'You’ve done that a lot in a short time. Please wait a while, then try again.'
            : 'That didn’t go through. Refresh the page and try again.');
        // The room moved on in the meantime: the server sent us to another page.
        if (new URL(response.url).pathname !== location.pathname) { window.GatherMotion.navigate(response.url); return; }
        const answer = new DOMParser().parseFromString(await response.text(), 'text/html');
        show(answer);

        const message = answer.querySelector('#inviteMessage');
        const failed = message.classList.contains('error');
        if (!failed && button.id === 'inviteAdd') document.querySelector('#inviteSearch').value = typed = '';
        filterContacts();
        report(message.textContent, failed, button);
    }

    // Only the rows that changed are new, so nothing jumps and the scroll position stays.
    function show(answer) {
        for (const fresh of answer.querySelectorAll('.contact')) {
            const old = document.querySelector(`.contact[data-user="${fresh.dataset.user}"]`);
            if (!old) document.querySelector('#inviteContacts').prepend(fresh);
            else if (old.className !== fresh.className || old.textContent !== fresh.textContent) old.replaceWith(fresh);
        }
        const names = new Set([...document.querySelectorAll('.memberIdentity b')].map(name => name.textContent));
        for (const id of ['inviteMembers', 'inviteMemberCount', 'inviteWaiting']) {
            document.getElementById(id).replaceChildren(...answer.getElementById(id).childNodes);
        }
        document.querySelectorAll('#inviteMembers .mem').forEach(row => {
            row.classList.toggle('new', !names.has(row.querySelector('.memberIdentity b').textContent));
        });
    }

    function report(text, failed, button) {
        const nearSearch = button.id === 'inviteAdd';
        announce(nearSearch ? text : '');
        document.querySelector('#inviteMessage').classList.toggle('error', failed);
        if (!nearSearch) window.gatherToast(text);
    }

    document.addEventListener('submit', async event => {
        const form = event.target;
        const button = event.submitter;
        if (!('invite' in form.dataset) || !button) return;
        event.preventDefault();
        if (button.classList.contains('sending')) return;
        // Read before anything waits or is disabled.
        const data = new FormData(form, button);
        const ask = form.dataset;
        if (ask.confirm && !await window.gatherConfirm({
            title: ask.confirm, text: ask.confirmText, confirm: ask.confirmYes, keep: ask.confirmKeep
        })) return;
        button.classList.add('sending');
        button.setAttribute('aria-busy', 'true');
        last = last.then(() => send(form, data, button)).catch(error => {
            report(error instanceof TypeError ? 'You seem to be offline. Check your connection and try again.' : error.message, true, button);
        }).then(() => {
            button.classList.remove('sending');
            button.removeAttribute('aria-busy');
        });
    });
})();
