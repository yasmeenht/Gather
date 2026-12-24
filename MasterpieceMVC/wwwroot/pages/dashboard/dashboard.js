/* The dashboard is drawn by Views/Dashboard/Index.cshtml. This file only reveals the cards when they scroll into view. */
(() => {
    'use strict';
    const cards = document.querySelectorAll('.dashboardReveal');
    const show = card => card.classList.add('visible', 'vis');

    if (matchMedia('(prefers-reduced-motion: reduce)').matches || !('IntersectionObserver' in window)) {
        cards.forEach(show);
        return;
    }
    const observer = new IntersectionObserver(entries => entries.forEach(entry => {
        if (!entry.isIntersecting) return;
        show(entry.target);
        observer.unobserve(entry.target);
    }), { threshold: .1 });
    cards.forEach(card => observer.observe(card));
})();
