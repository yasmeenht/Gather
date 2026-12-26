/* Choosing organisers: "All" ticks everyone, and the button says how many get the request. */
(() => {
    'use strict';
    function update() {
        const form = document.querySelector('[data-pick]');
        if (!form) return;
        const boxes = [...form.querySelectorAll('[name=partners]')];
        const chosen = boxes.filter(box => box.checked).length;
        const all = form.querySelector('[data-pick-all]');
        all.checked = chosen === boxes.length;
        all.indeterminate = chosen > 0 && chosen < boxes.length;
        const button = form.querySelector('[data-pick-send]');
        button.disabled = chosen === 0;
        button.firstChild.textContent = chosen > 1 ? `Send my request to ${chosen} ` : 'Send my request ';
    }
    document.addEventListener('change', event => {
        const form = event.target.closest('[data-pick]');
        if (!form) return;
        if (event.target.matches('[data-pick-all]')) form.querySelectorAll('[name=partners]').forEach(box => { box.checked = event.target.checked; });
        update();
    });
    document.addEventListener('gather:updated', update);
    // Ticks are not lost when an answer arrives while someone is choosing.
    window.gatherLiveWaits = () => Boolean(document.querySelector('[name=partners]:checked'));
    update();
})();
