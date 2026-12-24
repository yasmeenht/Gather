/* Invite page: filter the contacts while typing, and copy the invite link. Inviting itself is a normal form. */
(() => {
    'use strict';
    let typed = '';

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
        rows.forEach(row => { row.style.display = row.dataset.name.includes(search) ? '' : 'none'; });
        const nothing = document.querySelector('#inviteNoMatch');
        if (nothing) nothing.hidden = rows.some(row => row.style.display !== 'none');
    }

    document.addEventListener('input', event => {
        if (event.target.id !== 'inviteSearch') return;
        typed = event.target.value;
        announce('');
        filterContacts();
    });

    document.addEventListener('click', async event => {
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

    // After an invitation the page part is new: keep what the manager had typed.
    document.addEventListener('gather:updated', () => {
        const input = document.querySelector('#inviteSearch');
        if (input) input.value = typed;
        filterContacts();
    });
})();
