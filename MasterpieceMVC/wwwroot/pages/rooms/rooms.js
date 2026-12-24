/* Rooms list: each card slides in, and its bar grows, when it comes into view. */
(() => {
    'use strict';
    let observer;

    function reveal(card) {
        card.classList.add('vis');
        const bar = card.querySelector('[data-w]');
        if (bar) requestAnimationFrame(() => { bar.style.width = bar.dataset.w + '%'; });
    }

    function play() {
        observer?.disconnect();
        const cards = document.querySelectorAll('#app .rv');
        if (matchMedia('(prefers-reduced-motion: reduce)').matches) { cards.forEach(reveal); return; }
        observer = new IntersectionObserver(entries => entries.forEach(entry => {
            if (!entry.isIntersecting) return;
            reveal(entry.target);
            observer.unobserve(entry.target);
        }), { threshold: .08 });
        cards.forEach(card => observer.observe(card));
    }

    play();
    document.addEventListener('gather:updated', play);
})();
