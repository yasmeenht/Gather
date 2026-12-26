/* What every dialog needs for the keyboard and for screen readers. The scripts that open a dialog call
   const release = gatherDialog.hold(box, button) and, when it closes, release().
   hold: the dialog gets the name of its heading, the focus goes in and Tab stays in. release: the focus goes back to the button.
   Also here: "Skip to the content", the first link of every page. */
(() => {
    'use strict';
    const FIELDS = 'a[href],button,input:not([type=hidden]),select,textarea,summary,[tabindex="0"]';
    const open = [];
    let number = 0;
    const usable = box => [...box.querySelectorAll(FIELDS)].filter(item => !item.disabled && item.getClientRects().length);

    function hold(box, opener = document.activeElement) {
        if (!box.hasAttribute('aria-label') && !box.hasAttribute('aria-labelledby')) {
            const heading = box.querySelector('h1,h2,h3');
            if (heading) box.setAttribute('aria-labelledby', heading.id ||= 'dialogTitle' + ++number);
        }
        const dialog = { box };
        open.push(dialog);
        if (!box.contains(document.activeElement)) {
            const first = usable(box)[0];
            if (first) first.focus();
            else { box.tabIndex = -1; box.focus(); }
        }
        return () => {
            const index = open.indexOf(dialog);
            if (index < 0) return;
            open.splice(index, 1);
            if (opener?.isConnected && opener !== document.body) opener.focus({ preventScroll: true });
        };
    }

    document.addEventListener('keydown', event => {
        const box = open.findLast(dialog => dialog.box.isConnected)?.box;
        if (event.key !== 'Tab' || !box) return;
        const items = usable(box);
        if (!items.length) { event.preventDefault(); return; }
        const outside = !box.contains(document.activeElement), last = items.at(-1);
        if (event.shiftKey ? outside || document.activeElement === items[0] : outside || document.activeElement === last) {
            event.preventDefault();
            (event.shiftKey ? last : items[0]).focus();
        }
    });

    document.addEventListener('click', event => {
        if (!event.target.closest('.skipLink')) return;
        event.preventDefault();
        const main = document.querySelector('main, [role=main]');
        if (!main) return;
        main.tabIndex = -1;
        main.focus();
        main.scrollIntoView();
    });

    window.gatherDialog = { hold };
})();
