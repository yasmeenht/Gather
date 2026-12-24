/* Small dialogs. A button with data-dialog="address" opens the partial view from that address in a box.
   data-dialog-class adds a class to that box.
   A dialog that is already in the page (.scrim inside main) opens with the page.
   Escape, the backdrop and [data-close] close it; focus stays inside and returns to the button afterwards. */
(() => {
    'use strict';
    let opener;

    function close() {
        document.querySelector('.scrim')?.remove();
        document.body.style.overflow = '';
        opener?.focus();
    }

    async function open(button) {
        const response = await fetch(button.dataset.dialog, { headers: { 'X-Requested-With': 'XMLHttpRequest' } });
        if (response.status === 401) { location.reload(); return; }
        if (!response.ok) {
            // The server may explain why in a short text.
            const isText = response.headers.get('Content-Type')?.startsWith('text/plain');
            window.gatherToast(isText ? await response.text() : 'That didn’t open. Reload the page and try again.');
            return;
        }
        close();
        opener = button;
        const scrim = document.createElement('div');
        scrim.className = 'scrim';
        const box = 'modal ' + (button.dataset.dialogClass || '');
        scrim.innerHTML = '<div class="' + box + '" role="dialog" aria-modal="true">' + await response.text() + '</div>';
        show(scrim);
    }

    function show(scrim) {
        document.body.append(scrim);
        document.body.style.overflow = 'hidden';
        scrim.addEventListener('click', event => {
            if (event.target === scrim || event.target.closest('[data-close]')) close();
        });
        scrim.querySelector('input:not([type=hidden]),a,button')?.focus();
    }

    function showPageDialog() {
        const scrim = document.querySelector('main .scrim');
        if (scrim) show(scrim);
    }
    showPageDialog();
    document.addEventListener('gather:updated', showPageDialog);

    document.addEventListener('click', event => {
        const button = event.target.closest('[data-dialog]');
        if (button) open(button);
    });
    window.gatherCloseDialog = close;
    document.addEventListener('keydown', event => {
        const dialog = document.querySelector('.scrim .modal');
        if (!dialog) return;
        if (event.key === 'Escape') close();
        if (event.key !== 'Tab') return;
        const items = [...dialog.querySelectorAll('a[href],button,input:not([type=hidden]),select,textarea')];
        const first = items[0], last = items.at(-1);
        if (event.shiftKey && document.activeElement === first) { event.preventDefault(); last.focus(); }
        else if (!event.shiftKey && document.activeElement === last) { event.preventDefault(); first.focus(); }
    });
})();
