/* The tour editor: put places in order, and show the price a group will see while the guide types.
   The server calculates the real price again; this is only the preview. */
(() => {
    'use strict';
    const form = document.querySelector('#tourForm');
    if (!form) return;
    const list = form.querySelector('[data-stops]');
    const pick = form.querySelector('[data-stop-pick]');
    const range = form.querySelector('[data-price-range]');
    const calm = matchMedia('(prefers-reduced-motion: reduce)').matches;
    const money = value => (Math.round(value * 100) / 100).toLocaleString('en', { maximumFractionDigits: 2 }) + ' JD';
    const amount = name => Math.max(0, Number(form.elements[name].value) || 0);

    function price() {
        const stops = [...list.children];
        const included = form.elements.EntryIncluded.checked;
        const unknown = included ? [] : stops.filter(stop => stop.dataset.entry === '');
        const entry = included ? 0 : stops.reduce((sum, stop) => sum + Number(stop.dataset.entry || 0), 0);
        const [smallest, largest] = [Number(form.elements.MinGroup.value) || 1, Number(form.elements.MaxGroup.value) || 1];
        range.min = smallest;
        range.max = Math.max(smallest, largest);
        const people = Number(range.value);
        const group = amount('GroupPrice');
        const person = amount('PersonPrice') + Number(form.dataset.guideFee || 0);
        const each = group / people + person + entry;
        const ready = stops.length > 0 && group + person > 0 && !unknown.length;
        form.querySelector('[data-price-each]').textContent = ready ? money(each) : '–';
        form.querySelector('[data-price-people]').textContent = people;
        const lines = [];
        if (group) lines.push(`${money(group)} for the group, shared by ${people}`);
        if (person) lines.push(`${money(person)} each for the tour`);
        if (stops.length) lines.push(included ? 'Entry fees are in your price' : unknown.length
            ? `The entry fee of ${unknown.map(stop => stop.dataset.name).join(' and ')} is not known. Include the fees in your price, or groups cannot get this tour.`
            : entry ? `${money(entry)} each for entry` : 'Free entry');
        form.querySelector('[data-price-lines]').replaceChildren(...lines.map(text => Object.assign(document.createElement('li'), { textContent: text })));
    }

    function route() {
        const stops = [...list.children];
        stops.forEach((stop, index) => {
            const up = stop.querySelector('[data-move="-1"]');
            if (!up) return;
            up.disabled = index === 0;
            stop.querySelector('[data-move="1"]').disabled = index === stops.length - 1;
        });
        if (pick) {
            const used = stops.map(stop => stop.dataset.id);
            [...pick.options].forEach(option => { option.disabled = used.includes(option.value); });
            pick.disabled = stops.length >= 8;
        }
        price();
    }

    // The places slide to where they belong, so the eye can follow the change.
    function move(change) {
        const before = new Map([...list.children].map(stop => [stop, stop.offsetTop]));
        change();
        route();
        if (calm) return;
        for (const stop of list.children) {
            const from = before.get(stop);
            if (from === undefined) stop.animate([{ opacity: 0, scale: .96 }, { opacity: 1, scale: 1 }], { duration: 260, easing: 'ease-out' });
            else if (from !== stop.offsetTop) stop.animate([{ translate: `0 ${from - stop.offsetTop}px` }, { translate: '0 0' }], { duration: 280, easing: 'cubic-bezier(.2,.8,.2,1)' });
        }
    }

    pick?.addEventListener('change', () => {
        const template = form.querySelector(`template[data-stop="${CSS.escape(pick.value)}"]`);
        pick.value = '';
        if (template) move(() => list.append(template.content.cloneNode(true)));
    });
    list.addEventListener('click', event => {
        const button = event.target.closest('[data-move]');
        if (!button) return;
        const stop = button.closest('li');
        const way = button.dataset.move;
        move(() => {
            if (way === '0') stop.remove();
            else if (way === '-1') stop.previousElementSibling?.before(stop);
            else stop.nextElementSibling?.after(stop);
        });
        if (way === '0') pick.focus();
        else if (button.disabled) stop.querySelector('[data-move]:not(:disabled)').focus();
        else button.focus();
    });
    form.addEventListener('input', price);
    // Step-free and stairs exclude each other, but both may stay empty.
    form.addEventListener('change', event => {
        if (!event.target.matches('[data-one]') || !event.target.checked) return;
        form.querySelectorAll(`[data-one="${event.target.dataset.one}"]`).forEach(box => { box.checked = box === event.target; });
    });
    form.addEventListener('submit', event => {
        if (list.children.length) return;
        event.preventDefault();
        window.gatherHub.toast('Add at least one place to the route.');
        pick?.focus();
    });
    route();
    document.querySelector('.tourProblem')?.focus();
})();
