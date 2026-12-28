/* Homepage features and discovery: the visual templates live in the HTML. */
(function initializeHomeInteractions() {
    'use strict';

    const orbit = document.querySelector('.feature-orbit');
    // The How and Features pages share this script but have no carousel.
    const discoveryRail = document.querySelector('#drail');
    if (!orbit) { connectDiscovery(); openRequestedSection(); return; }
    const cards = [...orbit.querySelectorAll('.orbit-card')];
    const carousel = orbit.closest('.feature-showcase');
    const counter = carousel.querySelector('.orbit-position');
    const pauseButton = carousel.querySelector('[data-feature-toggle]');
    const reduceMotion = matchMedia('(prefers-reduced-motion: reduce)');
    let current = 0;
    let rotation = 0;
    let frame = 0;
    let paused = reduceMotion.matches;
    let inView = false;

    // Project each card from the same circle. The rear half passes behind the front cards.
    function drawOrbit(turn) {
        cards.forEach((card, index) => {
            const angle = (index - turn) * (2 * Math.PI / cards.length);
            const depth = Math.cos(angle);
            const x = Math.sin(angle) * 135 - 50;
            const y = (1 - depth) * 78;
            const tilt = Math.sin(angle) * 13;
            card.style.transform = 'translate(' + x + '%, ' + y + 'px) rotate(' + tilt + 'deg) scale(' + (.78 + .22 * Math.max(0, depth)) + ')';
            card.style.opacity = Math.max(0, Math.min(1, (depth + .05) * 1.12));
            card.style.zIndex = Math.round((depth + 1) * 100);
        });
    }

    function moveFeature(direction) {
        cancelAnimationFrame(frame);
        const from = rotation;
        current += direction;
        const target = current;
        const start = performance.now();
        function advance(now) {
            const progress = reduceMotion.matches ? 1 : Math.min((now - start) / 1000, 1);
            const eased = (1 - Math.cos(Math.PI * progress)) / 2;
            rotation = from + (target - from) * eased;
            drawOrbit(rotation);
            if (progress < 1) frame = requestAnimationFrame(advance);
            else updatePosition();
        }
        frame = requestAnimationFrame(advance);
    }

    function updatePosition() {
        const index = ((current % cards.length) + cards.length) % cards.length;
        counter.textContent = (index + 1) + ' / ' + cards.length;
        cards.forEach((card, cardIndex) => {
            const distance = (cardIndex - index + cards.length) % cards.length;
            const position = distance > cards.length / 2 ? distance - cards.length : distance;
            card.dataset.position = position;
            card.setAttribute('aria-hidden', String(Math.abs(position) > 1));
        });
    }

    function updatePauseButton() {
        pauseButton.textContent = paused ? 'Play' : 'Pause';
        pauseButton.setAttribute('aria-label', paused ? 'Play automatic rotation' : 'Pause automatic rotation');
    }

    pauseButton.addEventListener('click', () => {
        paused = !paused;
        updatePauseButton();
    });
    reduceMotion.addEventListener('change', event => {
        paused = event.matches;
        updatePauseButton();
    });

    new IntersectionObserver(([entry]) => { inView = entry.isIntersecting; }, {threshold: .25}).observe(orbit);
    setInterval(() => {
        if (!paused && inView && !document.hidden && !orbit.matches(':hover') &&
            !orbit.contains(document.activeElement)) moveFeature(1);
    }, 4200);

    for (const button of carousel.querySelectorAll('[data-feature-move]')) {
        button.addEventListener('click', () => moveFeature(Number(button.dataset.featureMove)));
    }

    orbit.addEventListener('keydown', event => {
        if (event.key !== 'ArrowLeft' && event.key !== 'ArrowRight') return;
        event.preventDefault();
        moveFeature(event.key === 'ArrowLeft' ? -1 : 1);
    });

    function filterDiscovery(button) {
        const category = button.dataset.f;
        const cards = [...discoveryRail.querySelectorAll('.disc')];
        for (const card of cards) {
            card.hidden = category !== 'All' && card.dataset.category !== category;
            card.classList.add('vis');
        }
        const empty = discoveryRail.querySelector('[data-no-places]');
        if (empty) empty.hidden = cards.some(card => !card.hidden);
        discoveryRail.scrollLeft = 0;
        updateRailButtons();
        for (const filterButton of document.querySelectorAll('#dfil .chip')) {
            const isSelected = filterButton === button;
            filterButton.classList.toggle('on', isSelected);
            filterButton.setAttribute('aria-pressed', String(isSelected));
        }
    }

    function updateRailButtons() {
        const end = discoveryRail.scrollWidth - discoveryRail.clientWidth;
        for (const button of document.querySelectorAll('[data-rail-move]')) {
            const back = button.dataset.railMove === '-1';
            button.disabled = back ? discoveryRail.scrollLeft < 8 : discoveryRail.scrollLeft > end - 8;
        }
    }

    function connectRail() {
        if (!discoveryRail) return;
        // A slightly diagonal trackpad gesture would move the cards and hold the page still.
        // Mostly vertical means the visitor wants to continue down the page.
        discoveryRail.addEventListener('wheel', event => {
            if (event.ctrlKey || event.shiftKey || !event.deltaX || Math.abs(event.deltaY) <= Math.abs(event.deltaX)) return;
            if (!event.cancelable) return;
            event.preventDefault();
            const unit = event.deltaMode === 1 ? 16 : event.deltaMode === 2 ? innerHeight : 1;
            window.scrollBy({ top: event.deltaY * unit, behavior: 'instant' });
        }, { passive: false });
        for (const button of document.querySelectorAll('[data-rail-move]')) {
            button.addEventListener('click', () => {
                const calm = matchMedia('(prefers-reduced-motion: reduce)').matches;
                const step = Math.max(240, discoveryRail.clientWidth * .8);
                discoveryRail.scrollBy({ left: Number(button.dataset.railMove) * step, behavior: calm ? 'instant' : 'smooth' });
            });
        }
        discoveryRail.addEventListener('scroll', updateRailButtons, { passive: true });
        window.addEventListener('resize', updateRailButtons);
        updateRailButtons();
    }

    function handleHomeClick(event) {
        const button = event.target.closest('[data-act]');
        if (!button) return;
        if (button.dataset.act === 'disc') filterDiscovery(button);
    }

    async function openRequestedSection() {
        let sectionName = location.hash.slice(1);
        if (!sectionName) sectionName = document.body.dataset.initialSection;
        if (!sectionName) return;
        // Never wait forever: background tabs pause animations, which left #how / #features on the hero (Q5).
        const atMost = (promise, ms) => Promise.race([promise, new Promise(function (resolve) { setTimeout(resolve, ms); })]);
        // Font metrics affect section positions and the measured scroll-story layout.
        if (document.fonts) await atMost(document.fonts.ready, 1500);
        const page = document.querySelector('#app .page');
        if (page) {
            // The page entrance moves its content. Wait for it before measuring the anchor.
            const entrances = page.getAnimations().map(function (animation) { return animation.finished.catch(function () { }); });
            await atMost(Promise.all(entrances), 1200);
        }
        const jump = function () { window.GatherPublic.scrollToSection(sectionName, 'instant'); };
        jump();
        // The story re-measures its height 400 ms after load (home-story.js); jump again once it has.
        setTimeout(jump, 500);
    }

    function connectDiscovery() {
        for (const button of document.querySelectorAll('#dfil .chip')) {
            button.setAttribute('aria-pressed', String(button.classList.contains('on')));
        }
        document.addEventListener('click', handleHomeClick);
        connectRail();
    }

    connectDiscovery();
    drawOrbit(0);
    updatePosition();
    updatePauseButton();
    openRequestedSection();
})();
