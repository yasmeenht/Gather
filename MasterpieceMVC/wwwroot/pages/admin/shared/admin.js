/* Helps every admin page. Razor draws the pages; gather-forms.js sends the forms and page-dialog.js opens the dialogs.
   This file searches while you type, opens the menu on a phone, signs out, and fades the page in. */
(() => {
    'use strict';
    const app = () => document.getElementById('app');

    // ---------- search ----------
    let timer;
    function search(form, wait) {
        clearTimeout(timer);
        // One search at a time: the next one waits until the last answer is here.
        timer = setTimeout(() => form.dataset.sending ? search(form, 50) : form.requestSubmit(), wait);
    }
    document.addEventListener('input', event => {
        if (event.target.matches('input[data-search]')) search(event.target.form, 250);
    });
    document.addEventListener('change', event => {
        if (event.target.matches('select[data-search]')) search(event.target.form, 0);
    });

    // ---------- menu and signing out ----------
    document.addEventListener('click', event => {
        const toggle = event.target.closest('[data-menu]');
        if (toggle) toggle.setAttribute('aria-expanded', String(document.querySelector('.adm').classList.toggle('sidebar-open')));
        if (event.target.closest('[data-logout]')) {
            event.preventDefault();
            document.getElementById('logout').submit();
        }
    });

    // ---------- after a form was sent ----------
    document.addEventListener('gather:updated', event => {
        const fresh = event.detail.element;
        if (fresh.dataset.subtitle) document.getElementById('subtitle').textContent = fresh.dataset.subtitle;
        // Only the first visit is animated.
        app().classList.add('noanim');
        // A refused form inside a dialog brings its own message.
        const message = !fresh.closest('main') && fresh.querySelector('.toast');
        if (message) { message.remove(); window.gatherToast(message.textContent); }
    });

    // ---------- a dialog has opened ----------
    async function suggest(place) {
        const address = place.dataset.suggestion;
        place.removeAttribute('data-suggestion');
        const response = await fetch(address, { headers: { 'X-Requested-With': 'XMLHttpRequest' } }).catch(() => null);
        if (response?.status !== 200) return;
        place.innerHTML = await response.text();
        place.hidden = false;
    }
    new MutationObserver(() => {
        const dialog = document.querySelector('body > .scrim .modal');
        if (!dialog) return;
        // page-dialog.js stops the page from scrolling; here that would move the menu, which stays in view.
        document.body.style.overflow = '';
        dialog.setAttribute('aria-label', dialog.querySelector('h2,h3')?.textContent || 'Admin review');
        const place = dialog.querySelector('[data-suggestion]');
        if (place) suggest(place);
    }).observe(document.body, { childList: true });

    // ---------- the page arrives ----------
    const watcher = new IntersectionObserver(entries => entries.forEach(entry => {
        if (!entry.isIntersecting) return;
        entry.target.classList.add('vis');
        watcher.unobserve(entry.target);
    }), { threshold: .12, rootMargin: '0px 0px -6% 0px' });
    document.querySelectorAll('.rv').forEach(card => watcher.observe(card));
    if (!matchMedia('(prefers-reduced-motion: reduce)').matches)
        document.querySelector('.adm > main').animate([{ opacity: .68 }, { opacity: 1 }], { duration: 220, easing: 'ease-out' });
})();
