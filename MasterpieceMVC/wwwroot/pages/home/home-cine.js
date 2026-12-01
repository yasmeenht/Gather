/* Home story. Scrolling moves one number, p, from 0 to 1; render(p) draws that moment.
   0    the three friends, apart, in the shape of the Gather mark
   .06  Layla's room   .27  Zaid's room   .46  Noor's room
   .65  all three side by side   .73  Gather collects what nobody said   .90  together on a terrace */
(() => {
    'use strict';
    const section = document.querySelector('#cine');
    if (!section || !window.GatherCrew || !window.GatherScenes) return;
    const $ = selector => section.querySelector(selector);
    const clamp = (x, a = 0, b = 1) => Math.min(b, Math.max(a, x));
    const part = (p, a, b) => clamp((p - a) / (b - a));
    const ease = t => t < .5 ? 4 * t * t * t : 1 - Math.pow(-2 * t + 2, 3) / 2;
    const back = t => 1 + 2.4 * Math.pow(t - 1, 3) + 1.4 * Math.pow(t - 1, 2);
    const mix = (a, b, t) => a + (b - a) * t;
    const still = matchMedia('(prefers-reduced-motion: reduce)');

    const FRIENDS = [
        { who: 'layla', name: 'Layla', wish: 'Street food', short: 'Street food', color: '#FF6A4D', on: '#fff', bg: 'linear-gradient(160deg,#5A4FD0,#2C2578)', mark: [.367, -.233], say: '#D1402A', start: .05, end: .27 },
        { who: 'zaid', name: 'Zaid', wish: 'Somewhere quiet', short: 'Quiet', color: '#3347FF', on: '#fff', bg: 'linear-gradient(160deg,#F0B062,#A5552A)', mark: [-.367, -.367], say: '#2A3BD6', start: .27, end: .46 },
        { who: 'noor', name: 'Noor', wish: 'Under 10 JD', short: 'Under 10 JD', color: '#FFE17A', on: '#14183A', bg: 'linear-gradient(160deg,#3FB5A6,#12575F)', mark: [-.033, .367], say: '#7A5CC8', start: .46, end: .65 }
    ];
    const CHAT = [[2, 'ok what are we doing tonight?'], [0, 'something fun? I’m starving 😩'], [1, 'idk, I’m easy. you pick'], [2, 'ugh, someone just decide 😅']];
    const SPOTS = { wide: [[.19, .27, -3], [.81, .24, 3], [.17, .5, 2], [.83, .5, -3]], tall: [[.3, .14, -3], [.68, .22, 3], [.29, .3, 2], [.7, .38, -2]] };
    const CAPTIONS = [[.1, .25, 'Everyone’s talking.'], [.3, .44, 'Nobody’s saying what they want.'], [.49, .63, 'So nobody decides.'], [.67, .72, 'Three friends. Three different evenings.'], [.735, .8, 'Then Gather steps in.'], [.81, .89, 'It hears what each person needs.']];

    /* ---------- build ---------- */
    const picture = (body, extra = '') => `<svg class="cine-layer ${extra}" viewBox="0 0 1600 1000" preserveAspectRatio="xMidYMid slice" aria-hidden="true" focusable="false">${body}</svg>`;
    const shared = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
    shared.setAttribute('width', 0); shared.setAttribute('height', 0); shared.setAttribute('aria-hidden', 'true'); shared.style.position = 'absolute';
    shared.innerHTML = `<defs>${GatherScenes.defs}</defs>`;
    section.prepend(shared);

    $('.cine-trio').innerHTML = FRIENDS.map(f => `<div class="cine-circle" style="--ring:${f.color};--bg:${f.bg}"><div>${GatherCrew.svg(f.who, { viewBox: '112 46 376 376' })}</div><b>${f.name}</b></div>`).join('');
    $('.cine-scenes').innerHTML = FRIENDS.map((f, i) => {
        const s = GatherScenes[f.who];
        return `<div class="cine-scene"><div class="cine-inner">${picture(s.back, 'far')}${s.seat ? picture(s.seat, 'near') : ''}<div class="cine-who">${GatherCrew.svg(f.who, { phone: true })}</div>${picture(s.front, 'near')}<div class="cine-dim"></div>
            ${CHAT.map(([from, text], k) => `<div class="cine-msg ${k % 2 ? 'right' : ''} ${from === i ? 'me' : ''}">${from === i ? '' : `<b style="color:${FRIENDS[from].say}">${FRIENDS[from].name}</b>`}${text}</div>`).join('')}
            <div class="cine-wish"><small>never said out loud</small><b>${f.wish}</b></div></div></div>`;
    }).join('') + FRIENDS.map(f => `<div class="cine-ring" style="--ring:${f.color}"></div>`).join('')
        + `<div class="cine-scene cine-together"><div class="cine-inner">${picture(GatherScenes.together.back, 'far')}${FRIENDS.map(f => `<div class="cine-who">${GatherCrew.svg(f.who)}</div>`).join('')}${picture(GatherScenes.together.front, 'near')}</div></div>`;
    $('.cine-orbs').innerHTML = FRIENDS.map(f => `<div class="cine-orb" style="--ring:${f.color};--on:${f.on}"><span>${f.short}</span></div>`).join('');

    const stage = $('.cine-stage'), text = $('.cine-text'), caption = $('.cine-cap'), end = $('.cine-end'), hint = $('.cine-hint'), skip = $('.cine-skip'), bar = $('.cine-bar'), orbsBox = $('.cine-orbs'), flash = $('.cine-flash');
    const trio = [...section.querySelectorAll('.cine-circle')].map(el => ({ el, rig: GatherCrew.rig(el.querySelector('svg')) }));
    const scenes = [...section.querySelectorAll('.cine-scene:not(.cine-together)')].map(el => ({ el, inner: el.querySelector('.cine-inner'), far: el.querySelector('.far'), near: [...el.querySelectorAll('.near')], who: el.querySelector('.cine-who'),
        rig: GatherCrew.rig(el.querySelector('.crew-figure')), dim: el.querySelector('.cine-dim'), msgs: [...el.querySelectorAll('.cine-msg')], wish: el.querySelector('.cine-wish') }));
    const rings = [...section.querySelectorAll('.cine-ring')], orbs = [...section.querySelectorAll('.cine-orb')];
    const party = { el: $('.cine-together'), inner: $('.cine-together .cine-inner'), far: $('.cine-together .far'), who: [...section.querySelectorAll('.cine-together .cine-who')] };
    party.rigs = party.who.map(el => GatherCrew.rig(el.querySelector('svg')));
    const navMark = document.querySelector('.nav .mark');

    /* ---------- measure ---------- */
    let W = 1, H = 1, tall = false, top = 0, travel = 1, D = 200, who = [1, 1], diagonal = 1;
    function measure() {
        W = stage.clientWidth; H = stage.clientHeight; tall = W <= 760;
        top = section.getBoundingClientRect().top + scrollY; travel = Math.max(1, section.offsetHeight - H); diagonal = Math.hypot(W, H);
        D = tall ? Math.min(W * .4, H * .2) : Math.min(W * .205, H * .37);
        const h = tall ? Math.min(H * .62, W * 1.28 * 686 / 600) : Math.min(H * .84, W * .62);
        who = [h * 600 / 686, h];
        for (const s of scenes) { s.who.style.width = who[0] + 'px'; s.who.style.height = who[1] + 'px'; }
        const ph = tall ? Math.min(H * .4, W * .62 * 686 / 600) : Math.min(H * .53, W * .36);
        party.who.forEach((el, i) => { el.style.height = ph + 'px'; el.style.width = ph * 600 / 686 + 'px'; el.style.left = (tall ? [20, 50, 80] : [28, 50, 72])[i] + '%'; el.style.bottom = (i === 1 ? .1 : .085) * H + 'px'; el.style.zIndex = i === 1 ? 1 : 2; });
    }
    const trioCentre = i => { const f = FRIENDS[i], k = tall ? 1.16 : 1.22; return [(tall ? W * .5 : W * .735) + f.mark[0] * D * k * 1.2, (tall ? H * .755 : H * .53) + f.mark[1] * D * k * 1.1]; };

    /* ---------- one moment ---------- */
    function feelings(i, p, time, split) {
        const f = FRIENDS[i], local = part(p, f.start + .02, f.end - .02), doubt = ease(part(local, .5, .72)), wow = ease(part(p, .75, .8)), glad = ease(part(p, .83, .88));
        let gx = 0, gy = .9;
        SPOTS.wide.forEach(([x, y], k) => { const u = ease(part(local, .1 + k * .13, .18 + k * .13)); gx = mix(gx, (x - .5) * 2.4, u); gy = mix(gy, (y - .42) * 2, u); });
        const back2phone = ease(part(local, .62, .72)); gx = mix(gx, 0, back2phone); gy = mix(gy, .8, back2phone);
        if (split) { gx = Math.sin(time * .7 + i * 2) * .5 * (1 - wow); gy = mix(.7, -1, wow); }
        scenes[i].rig.set({ gx, gy, brow: doubt * .3 + wow * 1.1 - glad * .4, browTilt: doubt * .85 * (1 - wow), tilt: Math.sin(time * .9 + i * 2) * 1.2 + doubt * (i % 2 ? -3 : 4) * (1 - wow), y: Math.sin(time * 1.6 + i) * 1.6 - wow * 4,
            blink: blinkAt(time, i), mouth: glad > .5 ? 'smile' : wow > .4 ? 'calm' : doubt > .4 ? 'worry' : 'calm' });
    }
    const blinkAt = (time, i) => { const t = (time + i * 1.37) % (3.6 + i * .5); return t < .13 ? 1 : 0; };

    function render(p, time = 0, smooth = 1) {
        p = clamp(p);
        const split = ease(part(p, .64, .7)), open = ease(part(p, .035, .115));
        /* opening */
        const gone = ease(part(p, .02, .07));
        text.style.opacity = 1 - gone; text.style.transform = `translate3d(${-70 * gone}px,0,0)`; text.style.visibility = gone >= 1 ? 'hidden' : 'visible';
        hint.style.opacity = 1 - part(p, .01, .03);
        const trioOn = p < .12;
        trio.forEach((t, i) => {
            t.el.style.visibility = trioOn ? 'visible' : 'hidden';
            if (!trioOn) return;
            const [x, y] = trioCentre(i), bob = Math.sin(time * .9 + i * 2.1) * 7, leave = i === 0 ? 0 : ease(part(p, .02, .08)), fade = i === 0 ? 1 - part(p, .045, .07) : 1 - leave, size = D * (i === 0 ? 1 + open * 1.4 : 1 - leave * .25);
            t.el.style.width = t.el.style.height = size + 'px'; t.el.style.opacity = fade;
            t.el.style.transform = `translate3d(${x - size / 2 + leave * (i === 1 ? -120 : 60)}px,${y - size / 2 + bob + leave * 90}px,0)`;
            t.rig.set({ gx: Math.sin(time * .5 + i * 2) * .7, gy: .35, blink: blinkAt(time, i), tilt: Math.sin(time * .8 + i) * 2, mouth: 'calm' }); t.rig.step(smooth);
        });
        /* rooms */
        scenes.forEach((s, i) => {
            const f = FRIENDS[i], grow = i === 0 ? open : ease(part(p, f.start - .035, f.start + .035)), shown = grow > 0 && p < .985 && (split > 0 || i >= lastRoom(p) - 1);
            s.el.style.visibility = shown ? 'visible' : 'hidden';
            rings[i].style.opacity = 0;
            if (!shown) return;
            const [cx, cy] = i === 0 ? trioCentre(0) : tall ? [W * .78, H * .34] : [W * .86, H * .46], r0 = i === 0 ? D / 2 : 0, r = mix(r0, diagonal, grow);
            s.el.style.zIndex = 8 + i;
            if (split > 0) {
                const a = i / 3, b = (2 - i) / 3, gap = 3 * split;
                s.el.style.clipPath = tall ? `inset(${a * H * split + (i ? gap : 0)}px 0 ${b * H * split + (i < 2 ? gap : 0)}px 0)` : `inset(0 ${b * W * split + (i < 2 ? gap : 0)}px 0 ${a * W * split + (i ? gap : 0)}px)`;
                s.inner.style.transform = tall ? `translate3d(0,${(i - 1) * H / 3 * split}px,0)` : `translate3d(${(i - 1) * W / 3 * split}px,0,0)`;
            } else {
                s.el.style.clipPath = grow >= 1 ? 'none' : `circle(${r}px at ${cx}px ${cy}px)`;
                s.inner.style.transform = 'none';
                if (grow > 0 && grow < 1) { rings[i].style.width = rings[i].style.height = r * 2 + 'px'; rings[i].style.transform = `translate3d(${cx - r}px,${cy - r}px,0)`; rings[i].style.opacity = 1 - part(grow, .5, 1); }
            }
            const local = part(p, f.start, f.end), drift = (local - .5) * 2, enter = ease(part(p, f.start - .02, f.start + .05));
            s.far.style.transform = `scale(1.09) translate3d(${-drift * W * .012}px,${(1 - enter) * H * .02}px,0)`;
            s.near.forEach(n => { n.style.transform = `scale(1.04) translate3d(${drift * W * .012}px,0,0)`; });
            s.who.style.transform = `translate3d(${drift * W * .006}px,${(1 - enter) * H * .1 + H * .01 - (tall ? H * .22 * split : 0)}px,0) scale(${mix(.94, 1.02, enter) * mix(1, tall ? .62 : .86, split)})`; s.who.style.transformOrigin = '50% 100%';
            s.dim.style.opacity = .42 * ease(part(p, .7, .77)) * (1 - .6 * ease(part(p, .85, .9)));
            feelings(i, p, time, split > .2); s.rig.step(smooth);
            const spots = tall ? SPOTS.tall : SPOTS.wide, inside = part(p, f.start + .02, f.end - .02), off = 1 - part(p, Math.max(f.end - .03, f.start), f.end - .005);
            s.msgs.forEach((m, k) => {
                const u = part(inside, .08 + k * .13, .2 + k * .13), b = back(u), [x, y, turn] = spots[k], side = k % 2 ? 1 : -1;
                m.style.opacity = clamp(u * 2.5) * off * (tall ? 1 - part(inside, .64, .7) : 1);
                m.style.visibility = m.style.opacity > 0 ? 'visible' : 'hidden';
                m.style.transform = `translate3d(${x * W + side * (1 - b) * 180}px,${y * H + (1 - b) * 60 + Math.sin(time * 1.1 + k * 1.7) * 4}px,0) translate(-50%,-50%) rotate(${turn + (1 - u) * side * 12}deg) scale(${.6 + .4 * b})`;
            });
            const w = part(inside, .68, .84), wb = back(w), rise = ease(part(p, .805, .85)), headY = H - who[1] * (tall ? 1.07 : mix(1, .86, split));
            const wy = mix(tall ? mix(headY - 34, H * .383, split) : Math.max(112, headY - 8), tall ? H * .5 : 60, rise), wx = tall ? mix(W / 2, W * .82, rise) : W / 2;
            s.wish.style.opacity = clamp(w * 2.2) * (i < 2 && split === 0 ? off + part(split, 0, .1) : 1) * (1 - part(p, .84, .852));
            s.wish.style.transform = `translate3d(${wx}px,${wy + (1 - wb) * 30 + Math.sin(time * 1.2 + i) * 4}px,0) translate(-50%,-50%) scale(${(.5 + .5 * wb) * (1 - .55 * rise) * (tall ? mix(1, .86, split) : 1)})`;
        });
        section.classList.toggle('cine-split', split > .5);
        gather(p, time);
        /* together */
        const iris = ease(part(p, .895, .955)), joined = iris > 0;
        party.el.style.visibility = joined ? 'visible' : 'hidden'; party.el.style.zIndex = 24;
        if (joined) {
            party.el.style.clipPath = iris >= 1 ? 'none' : `circle(${iris * diagonal}px at ${W / 2}px ${H * .36}px)`;
            party.far.style.transform = `scale(${mix(1.16, 1.04, ease(part(p, .9, 1)))})`;
            party.who.forEach((el, i) => { const u = back(part(p, .91 + i * .012, .955 + i * .012)); el.style.transform = `translate3d(0,${(1 - u) * H * .12}px,0)`; });
            const talk = Math.sin(time * .8), turn = [[.8, .05], [talk * .8, .05], [-.8, .05]];
            party.rigs.forEach((rig, i) => { rig.set({ gx: turn[i][0], gy: turn[i][1], brow: .35 + Math.sin(time * 1.3 + i) * .25, tilt: [4, talk * 2.5, -4][i] + Math.sin(time + i) * 1.4, y: Math.sin(time * 2.2 + i * 1.5) * 2, blink: blinkAt(time, i), mouth: Math.sin(time * .55 + i * 2.1) > -.35 ? 'laugh' : 'smile' }); rig.step(smooth); });
        }
        const fin = ease(part(p, .95, .99));
        end.style.opacity = fin; end.style.visibility = fin > 0 ? 'visible' : 'hidden'; end.style.transform = `translate3d(0,${(1 - fin) * 24}px,0)`; end.style.pointerEvents = fin > .9 ? 'auto' : 'none';
        skip.style.opacity = 1 - part(p, .93, .95); skip.style.visibility = p > .95 ? 'hidden' : 'visible';
        const line = CAPTIONS.find(c => p > c[0] && p < c[1]);
        if (line) caption.textContent = line[2];
        caption.style.opacity = line ? 1 : 0;
        bar.style.transform = `scaleX(${p})`;
    }
    const lastRoom = p => p >= FRIENDS[2].start - .035 ? 2 : p >= FRIENDS[1].start - .035 ? 1 : 0;

    // The three colours leave the logo, listen to each friend, and come back as one.
    function gather(p, time) {
        const on = p >= .725 && p < .97;
        orbsBox.style.visibility = on ? 'visible' : 'hidden';
        if (navMark) navMark.style.opacity = on ? 0 : 1;
        flash.style.opacity = p > .88 && p < .95 ? Math.sin(part(p, .88, .95) * Math.PI) * .95 : 0;
        if (!on) return;
        const box = navMark?.getBoundingClientRect(), origin = box && box.width ? [box.left + box.width / 2, box.top + box.height / 2] : [W / 2, 40];
        const fly = ease(part(p, .73, .8)), merge = ease(part(p, .865, .9)), home = ease(part(p, .925, .965));
        FRIENDS.forEach((f, i) => {
            const small = 12, big = tall ? Math.min(W * .2, 84) : Math.min(150, W * .105), whole = Math.min(W, H) * .2;
            const a = [origin[0] + f.mark[0] * 15, origin[1] + f.mark[1] * 15];
            const b = tall ? [W * .82, H * (i + .5) / 3] : [W * (i + .5) / 3, H * .19];
            const c = [W / 2 + f.mark[0] * whole * 1.0, H * .36 + f.mark[1] * whole * 1.0];
            const lift = Math.sin(fly * Math.PI) * (i - 1) * 40;
            let x = mix(mix(a[0], b[0], fly) + lift, c[0], merge), y = mix(mix(a[1], b[1], fly) + Math.sin(time * 1.4 + i * 2) * 5 * fly * (1 - merge), c[1], merge), d = mix(mix(small, big, fly), whole, merge);
            x = mix(x, origin[0] + f.mark[0] * 15, home); y = mix(y, origin[1] + f.mark[1] * 15, home); d = mix(d, small, home);
            const beat = 1 + Math.sin(part(p, .835, .868) * Math.PI) * .16;
            orbs[i].style.width = orbs[i].style.height = d + 'px';
            orbs[i].style.transform = `translate3d(${x - d / 2}px,${y - d / 2}px,0) scale(${beat})`;
            orbs[i].style.boxShadow = `0 0 ${d * .5}px ${f.color}, 0 0 ${d * 1.2}px ${f.color}80`;
            orbs[i].style.fontSize = Math.max(11, d * .15) + 'px';
            orbs[i].firstElementChild.style.opacity = part(p, .84, .855) * (1 - part(p, .868, .88));
        });
        flash.style.setProperty('--fy', '36%');
    }

    /* ---------- run ---------- */
    let current = 0, running = false, started = 0, last = 0;
    const target = () => clamp((scrollY - top) / travel);
    function tick(now) {
        if (!running) return;
        // Time based, so the story feels the same on slow and fast screens.
        const gap = target() - current, amount = 1 - Math.exp(-Math.max(0, now - last) / 1000 * 10);
        last = now;
        current = Math.abs(gap) < .0004 ? target() : current + gap * amount;
        render(current, (now - started) / 1000, amount);
        requestAnimationFrame(tick);
    }
    function refresh() { measure(); if (still.matches) render(0, 0, 1); else render(current = target(), 0, 1); }
    skip.addEventListener('click', () => { const next = document.querySelector('#how'); if (next) scrollTo({ top: next.getBoundingClientRect().top + scrollY - 70, behavior: still.matches ? 'auto' : 'smooth' }); });
    if (still.matches) section.classList.add('still');
    refresh();
    addEventListener('resize', refresh);
    document.fonts?.ready.then(refresh);
    if (!still.matches) new IntersectionObserver(entries => {
        const visible = entries.at(-1).isIntersecting;
        section.classList.toggle('playing', visible);
        if (visible && !running) { running = true; last = performance.now(); started ||= last; requestAnimationFrame(tick); }
        if (!visible) { running = false; if (navMark) navMark.style.opacity = 1; }
    }).observe(section);
    window.GatherCine = { render, measure, stop: () => { running = false; } };
})();
