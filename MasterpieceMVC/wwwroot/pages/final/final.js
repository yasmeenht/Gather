/* Final plan page: open the guides, copy or share the message, and show new answers of providers without a reload. */
(() => {
    'use strict';

    document.addEventListener('click', event => {
        if (event.target.closest('[data-show-guides]')) showGuides();
        if (event.target.closest('[data-brief-copy]')) copyMessage();
    });

    function showGuides() {
        const section = document.querySelector('.provider-plan-services');
        section.querySelector('details').open = true;
        const still = matchMedia('(prefers-reduced-motion: reduce)').matches;
        section.scrollIntoView({ behavior: still ? 'instant' : 'smooth', block: 'start' });
    }

    /* ---------- the message for the group chat ---------- */
    async function copyMessage() {
        const text = document.querySelector('[data-brief-text]');
        const status = document.querySelector('[data-brief-status]');
        try {
            await navigator.clipboard.writeText(text.value);
            status.textContent = 'Copied.';
        } catch {
            text.select();
            status.textContent = 'Select the text and copy it.';
        }
    }

    document.addEventListener('input', event => {
        if (!event.target.matches('[data-brief-text]')) return;
        document.querySelector('[data-brief-whatsapp]').href = 'https://wa.me/?text=' + encodeURIComponent(event.target.value);
    });

    /* ---------- reservations ---------- */
    // Reads the page again and replaces only the parts marked with data-fresh, so nothing the person typed is lost.
    async function refreshReservations() {
        const response = await fetch(location.href, { headers: { 'X-Requested-With': 'XMLHttpRequest' } }).catch(() => null);
        if (!response?.ok) return;
        const page = new DOMParser().parseFromString(await response.text(), 'text/html');
        for (const part of document.querySelectorAll('[data-fresh]')) {
            const fresh = page.getElementById(part.id);
            if (fresh) part.replaceWith(fresh);
        }
        // The list of guides keeps its filters: provider-dialog.js loads it again with them.
        const filters = document.querySelector('.provider-plan-services [data-guide-filters]');
        if (filters && !filters.contains(document.activeElement)) filters.dispatchEvent(new Event('change', { bubbles: true }));
    }

    window.addEventListener('focus', refreshReservations);
    document.addEventListener('gather:updated', event => {
        if (event.detail.element.closest('dialog')) refreshReservations();
    });
})();
