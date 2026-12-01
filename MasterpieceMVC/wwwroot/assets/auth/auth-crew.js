/* The Gather crew on the account pages: they follow what you type and never look at your password. */
(() => {
    'use strict';
    const box = document.querySelector('#gm'), page = document.querySelector('.auth');
    let update = () => {};

    function start() {
        const reduce = matchMedia('(prefers-reduced-motion: reduce)').matches;
        box.innerHTML = '<i class="crew-sofa"></i>' + GatherCrew.names.map(who => `<div class="crew-seat crew-${who}">${GatherCrew.svg(who, { hands: true })}</div>`).join('');
        const crew = [...box.querySelectorAll('.crew-figure')].map(GatherCrew.rig);
        let state = 'idle', aim = null, upset = 0, glance = { who: -1, gx: 0 };

        function focused() {
            const field = document.activeElement;
            if (!field || !page.contains(field)) return null;
            const password = field.closest('.pw');
            if (password) return { kind: password.querySelector('input').type === 'text' ? 'peek' : 'cover', field };
            return field.matches('input:not([type=checkbox]):not([type=radio]):not([type=hidden]),textarea') ? { kind: 'track', field } : null;
        }
        // Look at the end of the text being typed.
        function aimAt(field) {
            const r = field.getBoundingClientRect(), along = Math.min(1, (field.value || '').length / 30), x = r.left + 28 + along * Math.max(0, r.width - 56), y = r.top + r.height / 2;
            return crew.map(c => { const h = c.root.querySelector('[data-part="iris-l"]').getBoundingClientRect(), dx = x - h.left, dy = y - h.top, d = Math.hypot(dx, dy) || 1; return [dx / d, dy / d * 1.3]; });
        }
        update = () => {
            const now = focused();
            state = now ? now.kind : 'idle';
            aim = state === 'track' ? aimAt(now.field) : null;
            box.dataset.state = state;
            if (reduce) pose(0);
        };
        function pose(time, amount = 1) {
            crew.forEach((c, i) => {
                const beat = (time + i * 1.4) % (3.8 + i * .6) < .13 ? 1 : 0, breathe = Math.sin(time * 1.5 + i * 1.8) * 1.6;
                const p = { gx: 0, gy: .1, brow: 0, browTilt: 0, tilt: [2, 0, -2][i] + Math.sin(time * .7 + i) * .8, x: 0, y: breathe, blink: beat, hl: 0, hr: 0, spread: 0, mouth: 'smile' };
                if (state === 'idle' && glance.who === i) { p.gx = glance.gx; p.tilt += glance.gx * 4; }
                if (state === 'track' && aim) { p.gx = aim[i][0]; p.gy = aim[i][1]; p.brow = .45; p.tilt += aim[i][0] * 2; }
                if (state === 'cover') { p.blink = 1; p.hl = i === 1 ? 0 : 1; p.hr = 1; p.tilt = [-3, 5, 3][i]; p.y = 3; p.mouth = i === 1 ? 'smile' : 'laugh'; }
                if (state === 'peek') { p.gx = .8; p.gy = .05; p.brow = .8; p.hl = i === 1 ? 0 : 1; p.hr = i === 1 ? 0 : 1; p.spread = 1; p.tilt = [3, 4, 3][i]; p.mouth = i === 1 ? 'smile' : 'laugh'; }
                if (upset > performance.now() && state !== 'cover') { p.mouth = 'worry'; p.browTilt = .8; p.hl = p.hr = 0; }
                c.set(p); c.step(amount);
            });
        }
        document.addEventListener('focusin', update);
        document.addEventListener('focusout', () => setTimeout(update, 0));
        for (const type of ['input', 'keyup']) document.addEventListener(type, event => page.contains(event.target) && update());
        document.addEventListener('click', event => page.contains(event.target) && setTimeout(update, 0));
        document.addEventListener('invalid', () => { upset = performance.now() + 1800; }, true);
        addEventListener('resize', update);
        update();
        if (reduce) return;
        // Time based, so a gesture takes the same time on slow and fast screens.
        let last = performance.now(), checked = 0;
        const frame = now => {
            const seconds = Math.max(0, now - last) / 1000; last = now;
            if (now - checked > 250) { checked = now; update(); } // also notices autofill and focus set by the browser
            pose(now / 1000, 1 - Math.exp(-seconds * 8));
            requestAnimationFrame(frame);
        };
        requestAnimationFrame(frame);
        const chat = () => setTimeout(() => { const who = Math.floor(Math.random() * 3); glance = { who, gx: who === 0 ? .9 : who === 2 ? -.9 : Math.random() < .5 ? -.9 : .9 }; setTimeout(() => { glance = { who: -1, gx: 0 }; }, 1500); chat(); }, 2600 + Math.random() * 2400);
        chat();
    }

    function togglePassword(button) {
        const input = button.closest('.pw').querySelector('input'), show = input.type === 'password';
        input.type = show ? 'text' : 'password';
        const eye = show ? '<path d="M2 12s3.5-7 10-7c2 0 3.7.7 5.2 1.6M22 12s-3.5 7-10 7c-2 0-3.7-.7-5.2-1.6M3 3l18 18"/>' : '<path d="M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7S2 12 2 12z"/><circle cx="12" cy="12" r="3"/>';
        button.innerHTML = '<svg class="ic" viewBox="0 0 24 24" aria-hidden="true">' + eye + '</svg>';
        button.setAttribute('aria-pressed', String(show));
        button.setAttribute('aria-label', show ? 'Hide password' : 'Show password');
        input.focus({ preventScroll: true });
        update();
    }
    document.addEventListener('mousedown', event => { if (event.target.closest('.pwt')) event.preventDefault(); });
    document.addEventListener('click', event => { const button = event.target.closest('.pwt'); if (button) togglePassword(button); });
    if (box && page && window.GatherCrew) start();
})();
