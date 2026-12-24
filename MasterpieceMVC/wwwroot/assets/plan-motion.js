/* Reveal animations of the planning pages: cards slide in and bars grow to their width.
   It runs when the page opens and again after gather-forms.js has replaced a part of it. */
(() => {
    'use strict';
    function play() {
        requestAnimationFrame(() => {
            document.querySelectorAll('#app .rv').forEach(element => element.classList.add('vis'));
            document.querySelectorAll('#app [data-w]').forEach(element => { element.style.width = element.dataset.w + '%'; });
        });
    }
    play();
    document.addEventListener('gather:updated', play);
})();
