/* One Gather-styled "are you sure?" box for every page.
   gatherConfirm({ title, text, confirm, keep }) resolves true only when the person confirms.
   Escape, the backdrop and the keep button close it without changes; focus returns to where it was. */
(() => {
    'use strict';

    function gatherConfirm({ title, text, confirm = 'Confirm', keep = 'Cancel' }) {
        return new Promise((resolve) => {
            const opener = document.activeElement;
            const scrim = document.createElement('div');
            scrim.className = 'confirmScrim';
            scrim.innerHTML =
                '<div class="confirmBox" role="alertdialog" aria-modal="true" aria-labelledby="confirmTitle" aria-describedby="confirmText">' +
                '<h2 id="confirmTitle"></h2><p id="confirmText"></p>' +
                '<div class="confirmButtons"><button type="button" class="btn w" data-keep></button>' +
                '<button type="button" class="btn k" data-yes></button></div></div>';
            // textContent, so names typed by users can never become HTML.
            scrim.querySelector('h2').textContent = title;
            scrim.querySelector('p').textContent = text;
            const keepButton = scrim.querySelector('[data-keep]');
            const yesButton = scrim.querySelector('[data-yes]');
            keepButton.textContent = keep;
            yesButton.textContent = confirm;

            function close(result) {
                scrim.remove();
                document.body.style.overflow = '';
                document.removeEventListener('keydown', onKey, true);
                opener?.focus?.();
                resolve(result);
            }
            function onKey(event) {
                if (event.key === 'Escape') {
                    event.stopPropagation();
                    close(false);
                }
                // Keep Tab inside the two buttons.
                if (event.key === 'Tab') {
                    event.preventDefault();
                    (document.activeElement === keepButton ? yesButton : keepButton).focus();
                }
            }

            keepButton.addEventListener('click', () => close(false));
            yesButton.addEventListener('click', () => close(true));
            scrim.addEventListener('click', (event) => { if (event.target === scrim) close(false); });
            document.addEventListener('keydown', onKey, true);
            document.body.append(scrim);
            document.body.style.overflow = 'hidden';
            keepButton.focus();
        });
    }

    window.gatherConfirm = gatherConfirm;
})();
