/* The homepage below the story: the line of "How it works", the feature cards and the Discover row. */
(function initializeHome() {
    'use strict';

    const calm = matchMedia('(prefers-reduced-motion: reduce)');
    const clamp = value => Math.min(1, Math.max(0, value));

    // ---------- things that follow the scroll position ----------
    // read() says where something should be (0 to 1), draw(amount) puts it there. A short glide smooths the steps of a mouse wheel.
    const followers = [];
    let frame = 0;
    function follow(read, draw) {
        followers.push({ read, draw, now: null });
        start();
    }
    function step() {
        let moving = false;
        for (const item of followers) {
            const target = item.read();
            const rest = target - item.now;
            const arrived = item.now === null || calm.matches || Math.abs(rest) < .0004;
            const next = arrived ? target : item.now + rest * .16;
            if (next !== item.now) item.draw(item.now = next);
            if (!arrived) moving = true;
        }
        frame = moving ? requestAnimationFrame(step) : 0;
    }
    function start() { if (!frame) frame = requestAnimationFrame(step); }
    addEventListener('scroll', start, { passive: true });

    // ---------- How it works: the section stays while the scroll fills the line and wakes each step it reaches ----------
    function connectRoute() {
        const route = document.getElementById('route');
        if (!route) return;
        const steps = [...route.querySelectorAll('.step')];
        const [all, done] = route.querySelectorAll('.way path');
        const block = route.closest('.howPin');
        let length = 0, marks = [], upright = false;
        let held = null, room = null, from = 0, top = 0, travel = 0; // held stays in view; room is its parent, made taller by the travel

        // Holds the heading and the steps, or only the steps where both do not fit. If not even they fit, nothing is held.
        function pin() {
            const view = document.documentElement.clientHeight, menu = 78;
            if (held) { held.style.position = held.style.top = room.style.height = ''; }
            held = calm.matches ? null : [block, route].find(item => item.offsetHeight + menu + 8 <= view) || null;
            if (!held) return;
            room = held.parentElement;
            travel = Math.min(900, Math.max(620, view * .95));
            top = Math.round(menu + (view - menu - held.offsetHeight) / 2);
            from = held.getBoundingClientRect().top - room.getBoundingClientRect().top;
            room.style.height = room.offsetHeight + travel + 'px';
            held.style.position = 'sticky';
            held.style.top = top + 'px';
        }

        function lay() {
            upright = getComputedStyle(route).getPropertyValue('--upright').trim() === '1';
            const points = steps.map(item => {
                const dot = item.querySelector('.n');
                return [item.offsetLeft + dot.offsetLeft + dot.offsetWidth / 2, item.offsetTop + dot.offsetTop + dot.offsetHeight / 2];
            });
            let line = 'M' + points[0];
            for (let i = 1; i < points.length; i++) {
                const [x, y] = points[i - 1], [nextX, nextY] = points[i], middle = (x + nextX) / 2;
                line += upright ? 'L' + points[i] : 'C' + [middle, y, middle, nextY, nextX, nextY];
            }
            all.setAttribute('d', line);
            done.setAttribute('d', line);
            length = done.getTotalLength();
            // How far along the line each step stands.
            const axis = upright ? 'y' : 'x';
            marks = points.map(point => {
                let low = 0, high = length;
                for (let i = 0; i < 16; i++) {
                    const half = (low + high) / 2;
                    if (done.getPointAtLength(half)[axis] < point[upright ? 1 : 0]) low = half; else high = half;
                }
                return low / length;
            });
            marks[0] = .004;
            marks[marks.length - 1] = .996;
            done.style.strokeDasharray = length + ' ' + length;
            pin();
            const item = followers.find(entry => entry.draw === draw);
            if (item) { item.now = null; start(); }
        }
        function read() {
            // The last bit of the travel is a rest on the finished line, before the page moves on.
            if (held) return clamp((top - from - room.getBoundingClientRect().top) / (travel * .9));
            const box = route.getBoundingClientRect();
            return upright ? clamp((innerHeight * .62 - box.top - 40) / (box.height - 100)) : clamp((innerHeight * .74 - box.top) / (innerHeight * .52));
        }
        function draw(amount) {
            done.style.strokeDashoffset = length * (1 - amount);
            done.style.visibility = amount > 0 ? 'visible' : 'hidden';
            steps.forEach((item, index) => item.classList.toggle('on', amount >= marks[index]));
        }
        lay();
        follow(read, draw);
        new ResizeObserver(lay).observe(route);
        let size = innerWidth + 'x' + document.documentElement.clientHeight;
        addEventListener('resize', () => {
            const now = innerWidth + 'x' + document.documentElement.clientHeight;
            if (now !== size) { size = now; lay(); }
        });
        calm.addEventListener('change', lay);
        document.fonts?.ready.then(lay);
    }

    // ---------- Features: the cards travel on a circle ----------
    function connectFeatures() {
        const orbit = document.querySelector('.feature-orbit');
        if (!orbit) return;
        const cards = [...orbit.querySelectorAll('.orbit-card')];
        const pause = document.querySelector('[data-feature-toggle]');
        const MOVE = 480, STAY = 1350;
        let rotation = 0, glide = 0, paused = false, inView = false, restUntil = 0, drag = null;

        function draw(turn) {
            rotation = turn;
            cards.forEach((card, index) => {
                const angle = (index - turn) * (2 * Math.PI / cards.length), depth = Math.cos(angle);
                card.style.transform = 'translate(' + (Math.sin(angle) * 135 - 50) + '%, ' + (1 - depth) * 78 + 'px) rotate(' + Math.sin(angle) * 13 + 'deg) scale(' + (.78 + .22 * Math.max(0, depth)) + ')';
                card.style.opacity = clamp((depth + .05) * 1.12);
                card.style.zIndex = Math.round((depth + 1) * 100);
                card.style.pointerEvents = depth > .3 ? '' : 'none';
            });
        }
        function moveTo(target) {
            cancelAnimationFrame(glide);
            const from = rotation, began = performance.now();
            restUntil = began + MOVE + STAY;
            (function advance(now) {
                const amount = clamp((now - began) / MOVE);
                draw(from + (target - from) * (1 - Math.cos(Math.PI * amount)) / 2);
                if (amount < 1) glide = requestAnimationFrame(advance);
            })(began);
        }
        const isCalm = () => calm.matches;
        function layout() {
            // Without motion all six cards stand still next to each other.
            orbit.classList.toggle('still', isCalm());
            pause.hidden = isCalm();
            if (isCalm()) { cancelAnimationFrame(glide); cards.forEach(card => card.removeAttribute('style')); } else draw(Math.round(rotation));
        }

        new IntersectionObserver(([entry]) => { inView = entry.isIntersecting; }, { threshold: .25 }).observe(orbit);
        setInterval(() => {
            if (paused || drag || isCalm() || !inView || document.hidden || performance.now() < restUntil) return;
            if (orbit.matches(':hover') && matchMedia('(hover: hover)').matches || orbit.contains(document.activeElement)) return;
            moveTo(Math.round(rotation) + 1);
        }, 40);
        pause.addEventListener('click', () => {
            paused = !paused;
            pause.classList.toggle('paused', paused);
            pause.setAttribute('aria-label', paused ? 'Play the moving cards' : 'Pause the moving cards');
        });
        orbit.addEventListener('keydown', event => {
            if (isCalm() || event.key !== 'ArrowLeft' && event.key !== 'ArrowRight') return;
            event.preventDefault();
            moveTo(Math.round(rotation) + (event.key === 'ArrowLeft' ? -1 : 1));
        });
        // A finger or the mouse turns the circle; up and down still scrolls the page (touch-action in home.css).
        orbit.addEventListener('pointerdown', event => {
            if (isCalm() || event.button) return;
            cancelAnimationFrame(glide);
            drag = { x: event.clientX, from: rotation, moved: false, card: event.target.closest('.orbit-card') };
        });
        addEventListener('pointermove', event => {
            if (!drag) return;
            const distance = event.clientX - drag.x;
            if (Math.abs(distance) > 6) drag.moved = true;
            if (drag.moved) draw(drag.from - distance / (cards[0].offsetWidth * 1.1));
        });
        function release() {
            if (!drag) return;
            const { from, moved, card } = drag;
            drag = null;
            if (moved) {
                const turned = rotation - from;
                moveTo(Math.abs(turned) > .15 ? Math.round(from + Math.sign(turned) * Math.max(1, Math.round(Math.abs(turned)))) : Math.round(from));
            } else if (card) {
                // A tap on a side card brings it to the front.
                const here = Math.round(rotation), ahead = ((cards.indexOf(card) - here) % cards.length + cards.length) % cards.length;
                moveTo(here + (ahead > cards.length / 2 ? ahead - cards.length : ahead));
            }
        }
        addEventListener('pointerup', release);
        addEventListener('pointercancel', release);
        orbit.addEventListener('dragstart', event => event.preventDefault());
        calm.addEventListener('change', layout);
        layout();
    }

    // ---------- Discover: with a mouse the section stays while the wheel moves the cards sideways ----------
    function connectDiscover() {
        const section = document.getElementById('discover');
        const rail = document.getElementById('drail');
        if (!section || !rail) return;
        const track = rail.querySelector('.discTrack');
        const line = section.querySelector('.discLine i');
        const mouse = matchMedia('(hover: hover) and (pointer: fine) and (min-width: 700px) and (min-height: 540px)');
        const PACE = .8; // page pixels for one pixel of cards
        let travel = 0, pinned = false;

        const read = () => {
            if (!pinned) return 0;
            return clamp(-section.getBoundingClientRect().top / (travel * PACE));
        };
        const draw = amount => {
            track.style.transform = pinned ? 'translate3d(' + (-amount * travel).toFixed(1) + 'px,0,0)' : '';
            line.style.transform = 'scaleX(' + (pinned ? amount : 0).toFixed(4) + ')';
        };
        function lay() {
            section.classList.toggle('still', calm.matches);
            pinned = mouse.matches && !calm.matches;
            section.classList.toggle('pinned', pinned);
            travel = pinned ? Math.max(0, track.scrollWidth - rail.clientWidth) : 0;
            if (travel < 1) { pinned = false; section.classList.remove('pinned'); }
            section.style.height = pinned ? Math.round(innerHeight + travel * PACE) + 'px' : '';
            const item = followers.find(entry => entry.draw === draw);
            if (item) { item.now = null; start(); }
        }
        // The Tab key reaches cards that are still outside: scroll the page to where that card is in view.
        track.addEventListener('focusin', event => {
            rail.scrollLeft = pinned ? 0 : rail.scrollLeft;
            if (!pinned || !event.target.matches(':focus-visible')) return;
            const card = event.target.closest('.disc');
            const wanted = clamp((card.offsetLeft - (rail.clientWidth - card.offsetWidth) / 2) / travel);
            scrollTo({ top: section.getBoundingClientRect().top + scrollY + wanted * travel * PACE, behavior: 'instant' });
        });
        lay();
        follow(read, draw);
        addEventListener('resize', lay);
        mouse.addEventListener('change', lay);
        calm.addEventListener('change', lay);
        document.fonts?.ready.then(lay);
    }

    async function openRequestedSection() {
        const sectionName = location.hash.slice(1) || document.body.dataset.initialSection;
        if (!sectionName) return;
        // Never wait forever: background tabs pause animations, which left #how / #features on the hero (Q5).
        const atMost = (promise, ms) => Promise.race([promise, new Promise(resolve => setTimeout(resolve, ms))]);
        // The fonts and the page entrance both move the sections. Wait for them before measuring.
        if (document.fonts) await atMost(document.fonts.ready, 1500);
        const page = document.querySelector('#app .page');
        if (page) await atMost(Promise.all(page.getAnimations().map(animation => animation.finished.catch(() => { }))), 1200);
        const jump = () => window.GatherPublic.scrollToSection(sectionName, 'instant');
        jump();
        requestAnimationFrame(jump);
    }

    connectRoute();
    connectFeatures();
    connectDiscover();
    openRequestedSection();
})();
