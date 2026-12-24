/* Room page: copy the invite link, and show the link field of the meeting dialog only when it is needed. */
(() => {
    'use strict';

    async function copy(link) {
        try {
            await navigator.clipboard.writeText(link);
            window.gatherToast('Invite link copied');
        } catch {
            // The browser refused: show the link, ready to copy by hand.
            window.prompt('Invite link', link);
        }
    }

    document.addEventListener('click', event => {
        const button = event.target.closest('[data-copy]');
        if (button) copy(button.dataset.copy);
    });

    document.addEventListener('change', event => {
        if (!event.target.matches('[data-meeting-provider]')) return;
        const usesJitsi = event.target.value === 'jitsi';
        const field = document.querySelector('[data-meeting-link]');
        const input = field.querySelector('input');
        field.style.display = usesJitsi ? 'none' : '';
        input.required = !usesJitsi;
        input.disabled = usesJitsi;
    });
})();
