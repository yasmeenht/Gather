/* The table of the Event Studio. Things come onto it by dragging, by a click or with the keyboard.
   The page counts at once so the receipt moves with the hand; the server then answers with the real prices.
   Every change is kept as an unsent draft. The other side sees it only after "Send". */
(() => {
    'use strict';
    const calm = matchMedia('(prefers-reduced-motion: reduce)');
    const phone = matchMedia('(max-width: 899.98px)');
    const money = value => (Math.round(value * 100) / 100).toLocaleString('en-US', { maximumFractionDigits: 2 });
    const keyOf = line => line.kind + '-' + line.id;
    let root, state, lines, timer, saving = Promise.resolve(), dirty = false, drag = null, tab = 'panelBill';

    const $ = (selector, from = root) => from.querySelector(selector);
    const $$ = (selector, from = root) => [...from.querySelectorAll(selector)];
    const editing = () => root.dataset.turn === 'mine';
    const item = key => state.items.find(row => keyOf(row) === key);
    const token = key => $(`[data-tokens] > [data-key="${key}"]`);
    const say = text => { $('[data-say-change]').textContent = text; };

    // ---------- counting ----------
    const lineTotal = line => line.price * line.quantity * (line.unit === 'per_guest' ? state.guests : 1);
    const same = (a, b) => a && b && a.quantity === b.quantity && (a.note || '') === (b.note || '');

    function basket() {
        return JSON.stringify(lines.map(({ kind, id, quantity, note }) => ({ kind, id, quantity, note: note || null })));
    }

    function changed() {
        return lines.length !== state.sent.length || lines.some(line => !same(line, state.sent.find(old => keyOf(old) === keyOf(line))));
    }

    function roll(element, value) {
        const from = Number(element.dataset.value ?? element.textContent.replace(/[^\d.-]/g, '')) || 0;
        element.dataset.value = value;
        if (calm.matches || from === value) { element.textContent = money(value); return; }
        const start = performance.now();
        const step = now => {
            if (Number(element.dataset.value) !== value) return;
            const part = Math.min(1, (now - start) / 380);
            element.textContent = money(from + (value - from) * (1 - (1 - part) ** 3));
            if (part < 1) requestAnimationFrame(step);
        };
        requestAnimationFrame(step);
    }

    function showSum(total) {
        $$('[data-total]').forEach(element => roll(element, total));
        roll($('[data-each]'), total / Math.max(1, state.guests));
        const over = total > state.budget;
        const box = $('[data-budget]');
        box.classList.toggle('over', over);
        $('i', box).style.width = Math.min(100, state.budget > 0 ? total * 100 / state.budget : 0) + '%';
        roll($('[data-left]'), Math.abs(state.budget - total));
        $('[data-left-text]').textContent = over ? 'above the budget' : 'left';
    }

    // The little sticker on a thing: what is different from the last sent version.
    function mark() {
        for (const line of lines) {
            const thing = token(keyOf(line));
            const old = state.sent.find(row => keyOf(row) === keyOf(line));
            const [kind, text] = !state.version ? ['', ''] : !old ? ['added', 'New']
                : line.quantity !== old.quantity ? [line.quantity > old.quantity ? 'more' : 'fewer', `${old.quantity} to ${line.quantity}`]
                : (line.note || '') !== (old.note || '') ? ['note', 'New note'] : ['', ''];
            thing.dataset.mark = kind;
            $('[data-mark-text]', thing).textContent = text;
        }
        const gone = state.sent.filter(old => !lines.some(line => keyOf(line) === keyOf(old)));
        $('[data-removed]').hidden = gone.length === 0;
        $('[data-removed-list]').replaceChildren(...gone.map(line => {
            const back = document.createElement('button');
            back.type = 'button';
            back.textContent = line.name;
            back.title = 'Put it back';
            back.addEventListener('click', () => { if (item(keyOf(line))) add(keyOf(line), null, line.quantity, line.note); });
            return back;
        }));
    }

    function count() {
        for (const line of lines) {
            const row = $(`[data-bill="${keyOf(line)}"]`);
            if (!row) continue;
            $('[data-line-total]', row).textContent = money(lineTotal(line));
            $('[data-sum]', row).textContent = line.unit === 'per_event' ? 'fixed'
                : `${line.quantity} × ${money(line.price)}` + (line.unit === 'per_guest' ? ` × ${state.guests} guests` : line.unit === 'per_hour' ? ' per hour' : '');
        }
        showSum(lines.reduce((sum, line) => sum + lineTotal(line), 0));
        $('[data-empty]').hidden = lines.length > 0;
        $$('[data-bulbs] i').forEach((bulb, index) => bulb.classList.toggle('lit', index < lines.length));
        $$('[data-item]').forEach(card => card.classList.toggle('used', lines.some(line => keyOf(line) === card.dataset.item)));
        showChanged();
    }

    function showChanged() {
        const different = changed();
        root.dataset.changed = different;
        // "Ready to confirm" is about the version that was sent, not about what lies on the table now.
        const label = $('[data-state]');
        label.dataset.sent ??= label.textContent;
        label.textContent = different ? 'Your turn' : label.dataset.sent;
        const which = $('[data-which]');
        which.textContent = different ? 'Not sent yet' : which.dataset.which || 'Not sent yet';
        const undo = $('[data-start-over]');
        if (undo) undo.hidden = !different;
    }

    // ---------- keeping the draft ----------
    function touch() {
        dirty = true;
        mark();
        count();
        $('[data-kept]').textContent = '';
        clearTimeout(timer);
        timer = setTimeout(keep, 700);
    }

    function keepData() {
        const data = new FormData();
        data.set('version', state.version);
        data.set('basket', basket());
        data.set('__RequestVerificationToken', $('[data-send] [name=__RequestVerificationToken]').value);
        return data;
    }

    function keep() {
        clearTimeout(timer);
        if (!dirty || !editing()) return saving;
        dirty = false;
        const page = root;
        saving = saving.then(async () => {
            const response = await fetch(page.dataset.keep, { method: 'POST', body: keepData(), headers: { 'X-Requested-With': 'XMLHttpRequest' } });
            if (page !== root) return;
            if (response.status === 409 || response.status === 404) { window.gatherToast('This studio changed. Here is the latest version.'); page.dataset.liveStamp = ''; window.gatherLiveCheck?.(); return; }
            if (!response.ok) throw new Error();
            // The first change told the other side that work has started; that is my own news.
            const answer = await response.json();
            if (dirty) return;
            for (const line of answer.lines) { const cell = $(`[data-bill="${line.key}"] [data-line-total]`); if (cell) cell.textContent = money(line.total); }
            showSum(answer.total);
            $('[data-problems]').replaceChildren(...answer.problems.map(text => { const row = document.createElement('li'); row.textContent = text; return row; }));
            $('[data-kept]').textContent = 'Draft saved';
        }).catch(() => { dirty = true; $('[data-kept]').textContent = 'Not saved yet'; timer = setTimeout(keep, 5000); });
        return saving;
    }

    // ---------- things on the table ----------
    function fly(from, to) {
        if (calm.matches || !from || !to) return;
        const [a, b] = [from.getBoundingClientRect(), to.getBoundingClientRect()];
        const ghost = from.cloneNode(true);
        ghost.classList.add('flying');
        Object.assign(ghost.style, { left: a.left + 'px', top: a.top + 'px', width: a.width + 'px', height: a.height + 'px' });
        document.body.append(ghost);
        to.style.visibility = 'hidden';
        const [x, y] = [b.left - a.left, b.top - a.top];
        ghost.animate([
            { transform: 'none' },
            { transform: `translate(${x * .55}px, ${y * .55 - 70}px) scale(1.12) rotate(7deg)`, offset: .55 },
            { transform: `translate(${x}px, ${y}px) scale(${b.width / a.width}) rotate(0)` }
        ], { duration: 480, easing: 'cubic-bezier(.3,.7,.3,1)' }).finished.finally(() => { ghost.remove(); to.style.visibility = ''; land(to.closest('.tok')); });
    }

    function land(thing) {
        if (calm.matches || !thing) return;
        thing.animate([{ transform: 'translateY(-10px) scale(1.06)' }, { transform: 'translateY(0) scale(.96)', offset: .55 }, { transform: 'none' }], { duration: 340, easing: 'ease-out' });
    }

    function shake(thing) {
        if (!calm.matches) thing.animate([0, -5, 5, -3, 3, 0].map(x => ({ transform: `translateX(${x}px)` })), { duration: 320 });
    }

    function add(key, from, quantity = 1, note = null) {
        const thing = item(key);
        const card = $(`[data-item="${key}"]`);
        if (!editing() || !thing || !card) return;
        const line = lines.find(row => keyOf(row) === key);
        if (line) {
            const there = token(key);
            there.scrollIntoView({ block: 'nearest', behavior: calm.matches ? 'auto' : 'smooth' });
            if (line.unit === 'per_event') { shake(there); say(`${thing.name} is already on the table.`); window.gatherToast(`${thing.name} is already on the table`); return; }
            change(key, line.quantity + 1);
            fly(from, $('.ePic', there));
            return;
        }
        // An item that was in the last version keeps the price of that version while it holds; the server decides.
        lines.push({ kind: thing.kind, id: thing.id, quantity, note, price: thing.price, unit: thing.unit, name: thing.name });
        const fresh = $('[data-token]', card).content.firstElementChild.cloneNode(true);
        $('[data-tokens]').append(fresh);
        $('[data-bill-lines]').append($('[data-bill-line]', card).content.firstElementChild.cloneNode(true));
        if ($('[data-count]', fresh)) $('[data-count]', fresh).value = quantity;
        $('[data-note]', fresh).value = note || '';
        fresh.scrollIntoView({ block: 'nearest', behavior: 'auto' });
        if (from) fly(from, $('.ePic', fresh)); else land(fresh);
        say(`${thing.name} is on the table.`);
        touch();
    }

    function change(key, quantity) {
        const line = lines.find(row => keyOf(row) === key);
        const limit = item(key)?.limit ?? Number($('[data-count]', token(key))?.max) ?? 1;
        line.quantity = Math.max(1, Math.min(limit, Math.round(quantity) || 1));
        $('[data-count]', token(key)).value = line.quantity;
        say(`${line.name}: ${line.quantity}`);
        touch();
    }

    function remove(key) {
        const thing = token(key);
        const line = lines.find(row => keyOf(row) === key);
        const next = thing.nextElementSibling || thing.previousElementSibling;
        lines = lines.filter(row => row !== line);
        $(`[data-bill="${key}"]`)?.remove();
        if (thing.contains(document.activeElement)) (next ? $('[data-off]', next) : $('[data-find]')).focus({ preventScroll: true });
        thing.removeAttribute('data-key');
        if (calm.matches) thing.remove();
        else thing.animate([{ transform: 'none', opacity: 1 }, { transform: 'translateY(26px) rotate(9deg) scale(.7)', opacity: 0 }], { duration: 230, easing: 'ease-in' }).finished.finally(() => thing.remove());
        say(`${line.name} is off the table.`);
        touch();
    }

    // ---------- dragging ----------
    /* From the catalogue onto the table, or from the table away from it. A mouse drags at once.
       A finger first rests for a moment, so the catalogue still scrolls. */
    function press(event) {
        if (!root.contains(event.target) || event.button !== 0 || !editing()) return;
        const card = event.target.closest('[data-add]:not(:disabled)');
        const held = event.target.closest('[data-grab]');
        if (!card && !held) return;
        const key = card ? card.closest('[data-item]').dataset.item : held.closest('[data-key]')?.dataset.key;
        if (!key) return;
        drag = { key, card: Boolean(card), picture: $('.ePic', card || held), x: event.clientX, y: event.clientY, id: event.pointerId, on: false };
        if (event.pointerType !== 'mouse') drag.timer = setTimeout(() => { if (drag) lift(drag.x, drag.y); }, 230);
        else event.preventDefault();
    }

    function lift(x, y) {
        drag.on = true;
        const box = drag.picture.getBoundingClientRect();
        drag.ghost = drag.picture.cloneNode(true);
        drag.ghost.classList.add('dragging');
        Object.assign(drag.ghost.style, { width: Math.max(box.width, 76) + 'px', height: Math.max(box.height, 76) + 'px' });
        document.body.append(drag.ghost);
        root.classList.add(drag.card ? 'bringing' : 'taking');
        if (!drag.card) token(drag.key).classList.add('lifted');
        else if (phone.matches) shelf(false);
        navigator.vibrate?.(12);
        move(x, y);
    }

    function overTable(x, y) {
        const box = $('[data-table]').getBoundingClientRect();
        return x > box.left && x < box.right && y > box.top && y < box.bottom;
    }

    function move(x, y) {
        const lean = Math.max(-14, Math.min(14, (x - (drag.lastX ?? x)) * 1.2));
        drag.lastX = x;
        drag.ghost.style.transform = `translate(${x}px, ${y}px) translate(-50%, -60%) rotate(${lean}deg)`;
        root.classList.toggle('above', overTable(x, y));
    }

    function drop(x, y, cancelled) {
        const { key, card, ghost, on } = drag;
        clearTimeout(drag.timer);
        drag = null;
        if (!on) return;
        root.classList.remove('bringing', 'taking', 'above');
        token(key)?.classList.remove('lifted');
        addEventListener('click', stop, { capture: true, once: true });
        setTimeout(() => removeEventListener('click', stop, true), 0);
        const inside = overTable(x, y);
        if (!cancelled && card && inside) { ghost.style.transition = 'none'; add(key, ghost); }
        else if (!cancelled && !card && !inside) remove(key);
        ghost.remove();
    }

    const stop = event => { event.preventDefault(); event.stopPropagation(); };

    document.addEventListener('pointerdown', press);
    document.addEventListener('pointermove', event => {
        if (!drag || event.pointerId !== drag.id) return;
        const far = Math.hypot(event.clientX - drag.x, event.clientY - drag.y);
        if (!drag.on) {
            if (event.pointerType === 'mouse' ? far < 6 : true) { if (event.pointerType !== 'mouse' && far > 10) { clearTimeout(drag.timer); drag = null; } return; }
            lift(event.clientX, event.clientY);
        }
        move(event.clientX, event.clientY);
    });
    document.addEventListener('pointerup', event => { if (drag?.id === event.pointerId) drop(event.clientX, event.clientY, false); });
    document.addEventListener('pointercancel', event => { if (drag?.id === event.pointerId) drop(0, 0, true); });
    document.addEventListener('touchmove', event => { if (drag?.on) event.preventDefault(); }, { passive: false });
    document.addEventListener('contextmenu', event => { if (drag) event.preventDefault(); });

    // ---------- buttons and fields ----------
    function shelf(open) {
        root.classList.toggle('shelfOpen', open);
        if (open) $('[data-shelf-close]').focus({ preventScroll: true });
    }

    function side(open) { root.classList.toggle('sideOpen', open); }

    function show(name, focus) {
        tab = name;
        for (const button of $$('[role=tab]')) {
            const on = button.getAttribute('aria-controls') === name;
            button.setAttribute('aria-selected', on);
            button.tabIndex = on ? 0 : -1;
            if (on && focus) button.focus();
            document.getElementById(button.getAttribute('aria-controls')).hidden = !on;
        }
        if (name === 'panelTalk') $('[data-talk]').scrollTop = 1e6;
    }

    document.addEventListener('click', event => {
        if (!root.contains(event.target)) return;
        const near = selector => event.target.closest(selector);
        const key = near('[data-key]')?.dataset.key;
        const card = near('[data-add]');
        if (card) add(card.closest('[data-item]').dataset.item, $('.ePic', card));
        else if (near('[data-more]')) change(key, lines.find(row => keyOf(row) === key).quantity + 1);
        else if (near('[data-less]')) {
            const line = lines.find(row => keyOf(row) === key);
            if (line.quantity > 1) change(key, line.quantity - 1); else remove(key);
        }
        else if (near('[data-off]')) remove(key);
        else if (near('[role=tab]')) show(near('[role=tab]').getAttribute('aria-controls'));
        else if (near('[data-shelf-open]')) shelf(true);
        else if (near('[data-shelf-close]')) { shelf(false); $('[data-shelf-open]').focus(); }
        else if (near('[data-side-open]')) { event.preventDefault(); show('panelBill'); side(!root.classList.contains('sideOpen')); }
        else if (near('[data-start-over]')) startOver();
        else if (root.classList.contains('sideOpen') && !near('[data-side-panel]')) side(false);
    });

    async function startOver() {
        lines = state.sent.map(line => ({ ...line }));
        dirty = true;
        await keep();
        root.dataset.liveStamp = '';
        window.gatherLiveCheck?.();
    }

    document.addEventListener('keydown', event => {
        if (event.key === 'Escape') {
            if (drag) drop(0, 0, true);
            else if (root.classList.contains('shelfOpen')) { shelf(false); $('[data-shelf-open]').focus(); }
            else side(false);
        }
        if (event.target.matches?.('[role=tab]') && ['ArrowLeft', 'ArrowRight'].includes(event.key)) {
            const tabs = $$('[role=tab]');
            show(tabs[(tabs.indexOf(event.target) + (event.key === 'ArrowRight' ? 1 : tabs.length - 1)) % tabs.length].getAttribute('aria-controls'), true);
        }
        if (event.target.matches?.('[data-grab], [data-count]') && event.key === 'Enter') { event.preventDefault(); event.target.blur(); }
    });

    document.addEventListener('change', event => {
        if (event.target.matches('[data-count]')) change(event.target.closest('[data-key]').dataset.key, Number(event.target.value));
    });

    document.addEventListener('input', event => {
        if (event.target.matches('[data-note]')) {
            lines.find(row => keyOf(row) === event.target.closest('[data-key]').dataset.key).note = event.target.value.trim();
            touch();
        }
        if (event.target.matches('[data-find]')) {
            const words = event.target.value.trim().toLowerCase();
            $$('[data-item]').forEach(card => { card.hidden = !card.dataset.words.includes(words); });
            $$('[data-group]').forEach(group => { group.hidden = !$('[data-item]:not([hidden])', group); });
        }
    });

    // Runs before gather-forms.js sends the form, so the basket goes along.
    document.addEventListener('submit', event => {
        if (!event.target.matches('[data-send]')) return;
        clearTimeout(timer);
        dirty = false;
        $('[data-basket-field]', event.target).value = basket();
    }, true);

    addEventListener('pagehide', () => { if (dirty && editing()) navigator.sendBeacon(root.dataset.keep, keepData()); });

    window.gatherLiveWaits = () => Boolean(drag) || document.activeElement?.matches?.('[data-count], [data-note]');
    window.gatherBeforeLive = () => dirty ? keep() : saving;

    function start(event) {
        const before = root;
        root = document.getElementById('studio');
        if (!root || root === before) return;
        state = JSON.parse($('[data-basket]').textContent);
        lines = state.lines.map(line => ({ ...line }));
        dirty = false;
        if (before?.classList.contains('shelfOpen') && editing()) root.classList.add('shelfOpen');
        if (before?.classList.contains('sideOpen')) root.classList.add('sideOpen');
        show(tab);
        if (editing()) {
            $$('[data-item]').forEach(card => card.classList.toggle('used', lines.some(line => keyOf(line) === card.dataset.item)));
            showChanged();
        }
        // The turn just came to this side: the lamp swings over, and the change is said once.
        if (event && before.dataset.turn !== root.dataset.turn && editing()) {
            root.classList.add('turned');
            if (event.detail?.live) window.gatherToast('It’s your turn');
        }
        if (event?.detail?.live && root.dataset.phase === 'confirmed' && before.dataset.phase !== 'confirmed') window.GatherMotion?.confetti(90);
    }
    document.addEventListener('gather:updated', start);
    start();
})();
