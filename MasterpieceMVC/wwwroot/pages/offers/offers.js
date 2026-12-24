/* "Photos & details" links open the offer they point to, also when the address already contains #offer-5. */
(() => {
    'use strict';
    const open = hash => { if (/^#offer-\d+$/.test(hash)) document.querySelector(hash)?.setAttribute('open', ''); };
    open(location.hash);
    document.addEventListener('click', event => {
        const link = event.target.closest('a[href^="#offer-"]');
        if (link) open(link.hash);
    });
})();
