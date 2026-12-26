/* The preference steps. The server shows one step at a time and saves a draft whenever the step changes.
   This file handles what happens inside a step: the calendar, the hour sliders, the choices and the map.
   Every answer lives in a form field, so the form always sends exactly what the page shows.
   Changes that were not sent yet wait in this browser tab, so a reload keeps them. */
(() => {
    'use strict';
    const FIRST_HOUR = 9, LAST_HOUR = 24;
    let form, unsentKey;
    let sentAnswers = '';     // the answers the server already has
    let sameHours = false;    // "Apply these hours to all selected days"
    let chosenOrder = [];     // the chosen days, oldest choice first: a new day copies the hours of the first one
    let month = 0;            // which month of the calendar is open
    let drag = null;          // the hour handle that is being moved

    const all = selector => [...form.querySelectorAll(selector)];
    const one = selector => form.querySelector(selector);
    const setText = (selector, text) => all(selector).forEach(element => { element.textContent = text; });

    /* ---------- 1 · availability ---------- */
    const dayCards = () => all('[data-free-day]');
    const firstCard = () => one(`[data-free-day="${chosenOrder[0]}"]`);
    const hoursOf = card => [...card.querySelectorAll('[data-hour]')].map(input => Number(input.value));

    function hourText(hour) {
        return (hour % 12 || 12) + ':00 ' + (hour >= 12 && hour < 24 ? 'PM' : 'AM');
    }

    // Draws one day from its two hidden values.
    function drawHours(card) {
        const [from, to] = hoursOf(card);
        const position = hour => (hour - FIRST_HOUR) / (LAST_HOUR - FIRST_HOUR) * 100;
        const fill = card.querySelector('.fill');
        fill.style.left = position(from) + '%';
        fill.style.width = position(to) - position(from) + '%';
        card.querySelector('[data-hours-text]').textContent = hourText(from) + ' → ' + hourText(to);
        const day = card.querySelector('[data-day-name]').textContent;
        for (const [name, hour, label] of [['from', from, 'Start'], ['to', to, 'End']]) {
            const handle = card.querySelector(`[data-handle="${name}"]`);
            handle.style.left = position(hour) + '%';
            handle.setAttribute('aria-label', label + ' time for ' + day);
            handle.setAttribute('aria-valuenow', hour);
        }
    }

    function setHours(card, [from, to]) {
        card.querySelector('[data-hour="from"]').value = from;
        card.querySelector('[data-hour="to"]').value = to;
        drawHours(card);
    }

    // Moves one handle. The day keeps at least one hour.
    function moveHandle(handle, hour) {
        const card = handle.closest('[data-free-day]');
        let [from, to] = hoursOf(card);
        if (handle.dataset.handle === 'from') from = Math.max(FIRST_HOUR, Math.min(hour, to - 1));
        else to = Math.min(LAST_HOUR, Math.max(hour, from + 1));
        (sameHours ? dayCards() : [card]).forEach(target => setHours(target, [from, to]));
    }

    function addDay(date, hours) {
        const box = document.createElement('div');
        box.innerHTML = document.querySelector('#newDay').innerHTML.replaceAll('0001-01-01', date);
        const card = box.firstElementChild;
        card.querySelector('[data-day-name]').textContent = one(`[data-day="${date}"]`)?.dataset.name ?? date;
        // Days stand in the order of the calendar.
        const later = dayCards().find(other => other.dataset.freeDay > date);
        (later || one('[data-no-days]')).before(card);
        setHours(card, hours);
        chosenOrder.push(date);
    }

    function toggleDay(date) {
        const card = one(`[data-free-day="${date}"]`);
        if (card) {
            card.remove();
            chosenOrder = chosenOrder.filter(day => day !== date);
        } else addDay(date, firstCard() ? hoursOf(firstCard()) : [18, 22]);
        drawCalendar();
    }

    function drawCalendar() {
        const chosen = dayCards().map(card => card.dataset.freeDay);
        for (const button of all('[data-day]:not(:disabled)')) {
            const on = chosen.includes(button.dataset.day);
            button.className = on ? 'on' : 'win';
            button.setAttribute('aria-pressed', on);
        }
        setText('[data-selected-days]', chosen.length + ' selected');
        all('[data-month]').forEach((calendar, index) => { calendar.hidden = index !== month; });
        one('[data-no-days]').hidden = chosen.length > 0;
        one('[data-apply-all]').hidden = chosen.length === 0;
        one('[data-apply-all] .sw').classList.toggle('on', sameHours);
    }

    /* ---------- 2 · budget ---------- */
    function drawBudget() {
        const slider = one('#budgetSlider');
        slider.style.setProperty('--v', (form.Budget.value - slider.min) / (slider.max - slider.min) * 100 + '%');
        setText('[data-budget-text]', form.Budget.value);
    }

    /* ---------- 3 · what do you want ---------- */
    function chooseAnswer(button) {
        const question = button.closest('[data-question]');
        const box = question.querySelector(`input[value="${button.dataset.answer}"]`);
        if (question.dataset.many === 'true') box.checked = !box.checked;
        else question.querySelectorAll('input').forEach(input => { input.checked = input === box && !input.checked; }); // Press again to clear.
        drawAnswers();
    }

    function drawAnswers() {
        for (const button of all('[data-answer]')) {
            const on = one(`[name="OptionIds"][value="${button.dataset.answer}"]`).checked;
            button.classList.toggle('on', on);
            button.setAttribute('aria-pressed', on);
        }
    }

    /* ---------- 4 · location ---------- */
    const isTrip = () => form.DistanceUnit.value === 'minutes';

    function distanceText(value) {
        if (!value) return 'Any';
        if (!isTrip()) return value;
        const hours = Math.floor(value / 60), minutes = value % 60;
        return [hours && hours + ' h', minutes && minutes + ' min'].filter(Boolean).join(' ');
    }

    function drawLocation() {
        // An empty area means the first button: "Anywhere in …".
        const chips = all('[data-area]');
        const chosen = form.Area.value || chips[0].dataset.area;
        for (const chip of chips) {
            chip.classList.toggle('ink', chip.dataset.area === chosen);
            chip.style.opacity = chip.dataset.area === chosen ? 0 : '';
        }
        setText('[data-area-text]', chosen);
        for (const pin of all('[data-pin]')) pin.toggleAttribute('hidden', pin.dataset.pin !== chosen);
        const pin = one('[data-pin]:not([hidden])');

        const distance = form.MaxDistance.value;
        const slider = one('#distanceSlider');
        if (!distance) slider.value = slider.max;
        const share = (slider.value - slider.min) / (slider.max - slider.min);
        slider.style.setProperty('--v', share * 100 + '%');
        slider.setAttribute('aria-valuetext', distanceText(distance));
        const circle = one('.mapr');
        circle.setAttribute('cx', pin.dataset.x);
        circle.setAttribute('cy', pin.dataset.y);
        circle.setAttribute('r', distance ? 13 + share * 247 : 0.01);
        setText('[data-distance-text]', distanceText(distance));
        setText('[data-distance-unit]', distance && !isTrip() ? 'km' : '');
        one('[data-any-distance]').classList.toggle('ink', !distance);
        if (!isTrip()) drawOrigin(distance);
    }

    // Distance is checked only from a point the member shares, in a straight line, by the server.
    function drawOrigin(distance) {
        const shared = form.OriginLatitude.value !== '';
        let text = 'Optional. To use your distance, add your starting point. It is rounded to about 1 km. Without one, distance doesn’t filter places.';
        if (shared) text = 'Your starting point is added. Choose a distance to use it.';
        if (shared && distance) text = `Your starting point is added. Places with a known location further than ${distance} km in a straight line are left out.`;
        setText('#originNote', text);
        setText('[data-share-origin]', shared ? 'Update my location' : 'Use my current location');
        one('[data-remove-origin]').hidden = !shared;
    }

    function setOrigin(latitude, longitude) {
        form.OriginLatitude.value = latitude;
        form.OriginLongitude.value = longitude;
        drawLocation();
        keepUnsent();
    }

    function shareOrigin() {
        if (!navigator.geolocation) return window.gatherToast('This browser can’t share a location.');
        // Two decimals is about 1 km: enough for distances, and it does not store an address.
        navigator.geolocation.getCurrentPosition(
            ({ coords }) => setOrigin(Number(coords.latitude.toFixed(2)), Number(coords.longitude.toFixed(2))),
            () => window.gatherToast('Your location wasn’t shared. You can continue without it.'), { timeout: 10000 });
    }

    /* ---------- 5 · my wish, and the switches of step 3 ---------- */
    const SAYS = { want: 'you want this. Press to avoid it instead', avoid: 'you want to avoid this. Press to remove it', '': 'press to add it to Yes please' };

    // A word lives in the list, in "Yes please" or in "Rather not". Its hidden field says the same to the server.
    function placeWord(word, state) {
        word.dataset.state = state;
        const field = word.querySelector('input');
        field.name = state === 'avoid' ? 'AvoidIds' : 'WantIds';
        field.disabled = state === '';
        (state ? one(`[data-tray="${state}"]`) : one(`[data-home="${word.dataset.trait}"]`)).append(word);
    }

    function pressWord(word) {
        // Once the member moves a word, it is their own choice.
        word.querySelector('small')?.remove();
        placeWord(word, { '': 'want', want: 'avoid', avoid: '' }[word.dataset.state]);
        word.classList.remove('landed');
        void word.offsetWidth;
        word.classList.add('landed');
        drawWish();
        word.focus({ preventScroll: true });
    }

    function drawWish() {
        setText('#wishcount', form.Wishes.value.length + '/300');
        for (const word of all('.wishWord')) word.setAttribute('aria-label', word.dataset.name + ': ' + SAYS[word.dataset.state]);
        for (const tray of all('[data-tray]')) tray.nextElementSibling.hidden = tray.children.length > 0;
        for (const group of all('[data-pool]')) group.hidden = !group.querySelector('.wishWord');
        for (const toggle of all('.guideToggle')) toggle.classList.toggle('on', toggle.querySelector('input').checked);
    }

    function drawAll() {
        dayCards().forEach(drawHours);
        drawCalendar();
        drawBudget();
        drawAnswers();
        drawLocation();
        drawWish();
    }

    /* ---------- answers that were not sent yet ---------- */
    const singleFields = ['Budget', 'Area', 'MaxDistance', 'OriginLatitude', 'OriginLongitude', 'Wishes'];

    function readAnswers() {
        return JSON.stringify({
            fields: Object.fromEntries(singleFields.filter(name => form[name]).map(name => [name, form[name].value])),
            days: dayCards().map(card => [card.dataset.freeDay, hoursOf(card)]),
            choices: all('[name="OptionIds"]:checked').map(box => box.value),
            stepFree: form.NeedsStepFree.checked,
            matters: all('[name="Matters"]:checked').map(box => box.value),
            words: all('.wishWord').filter(word => word.dataset.state).map(word => [word.dataset.trait, word.dataset.state])
        });
    }

    function keepUnsent() {
        const answers = readAnswers();
        try {
            if (answers === sentAnswers) sessionStorage.removeItem(unsentKey);
            else sessionStorage.setItem(unsentKey, answers);
        } catch { /* storage is full or blocked: the next step still saves to the server */ }
    }

    function restoreUnsent() {
        const saved = JSON.parse(sessionStorage.getItem(unsentKey));
        if (!saved) return false;
        for (const [name, value] of Object.entries(saved.fields)) if (form[name]) form[name].value = value;
        one('#budgetSlider').value = saved.fields.Budget;
        if (saved.fields.MaxDistance) one('#distanceSlider').value = saved.fields.MaxDistance;
        dayCards().forEach(card => card.remove());
        chosenOrder = [];
        saved.days.forEach(([date, hours]) => addDay(date, hours));
        all('[name="OptionIds"]').forEach(box => { box.checked = saved.choices.includes(box.value); });
        form.NeedsStepFree.checked = saved.stepFree;
        all('[name="Matters"]').forEach(box => { box.checked = saved.matters.includes(box.value); });
        const words = Object.fromEntries(saved.words);
        all('.wishWord').forEach(word => { if (word.dataset.state !== (words[word.dataset.trait] ?? '')) placeWord(word, words[word.dataset.trait] ?? ''); });
        return true;
    }

    /* ---------- start, and again after every step ---------- */
    function start(afterStep) {
        const page = document.querySelector('#app');
        // With the member: on a shared computer the next person must not find the answers of the one before.
        unsentKey = `gather.prefs.unsent3.${page.dataset.member}.${page.dataset.room}`;
        form = document.querySelector('#prefForm');
        // Submitted answers are final: old changes of this tab must not come back.
        if (afterStep || !form) sessionStorage.removeItem(unsentKey);
        if (!form) return;

        const guides = document.querySelector('#prefGuides');
        if (guides) {
            one('[data-guides-here]').replaceWith(...guides.children);
            guides.remove();
        }
        const days = dayCards().map(card => card.dataset.freeDay);
        chosenOrder = [...chosenOrder.filter(day => days.includes(day)), ...days.filter(day => !chosenOrder.includes(day))];
        sentAnswers = readAnswers();
        const restored = restoreUnsent();
        drawAll();
        if (afterStep) {
            window.scrollTo({ top: 0, behavior: 'instant' });
            one('h1').focus({ preventScroll: true });
        }
        // The review is written by the server, so it needs the newest answers first.
        if (restored && form.dataset.step === '6') sendStep(6);
    }

    function sendStep(step) {
        const button = document.createElement('button');
        button.hidden = true;
        button.name = 'step';
        button.value = step;
        form.append(button);
        form.requestSubmit(button);
    }

    // After a tap the step slides in again.
    function replay() {
        form.classList.remove('anim-in', 'back');
        void form.offsetWidth;
        form.classList.add('anim-in');
    }

    /* ---------- events ---------- */
    document.addEventListener('click', event => {
        const button = event.target.closest('#prefForm button[type="button"]');
        if (!button || button.closest('[data-guide-list]')) return;
        const data = button.dataset;
        if (data.day) toggleDay(data.day);
        else if ('removeDay' in data) toggleDay(button.closest('[data-free-day]').dataset.freeDay);
        else if (data.otherMonth) {
            month += Number(data.otherMonth);
            drawCalendar();
            one('[data-month]:not([hidden]) .days button:not(:disabled)')?.focus();
        } else if (button.closest('[data-apply-all]')) {
            sameHours = !sameHours;
            if (sameHours) dayCards().forEach(card => setHours(card, hoursOf(firstCard())));
            drawCalendar();
        } else if (data.answer) chooseAnswer(button);
        else if (data.trait) {
            pressWord(button);
            return keepUnsent();
        }
        else if (data.area) {
            form.Area.value = data.area.startsWith('Anywhere in ') ? '' : data.area;
            drawLocation();
        } else if ('anyDistance' in data) {
            form.MaxDistance.value = '';
            drawLocation();
        } else if ('shareOrigin' in data) return shareOrigin();
        else if ('removeOrigin' in data) return setOrigin('', '');
        else return;
        one('#prefError').textContent = '';
        replay();
        keepUnsent();
    });

    document.addEventListener('input', event => {
        if (!form?.contains(event.target)) return;
        if (event.target.id === 'budgetSlider') { form.Budget.value = event.target.value; drawBudget(); }
        if (event.target.id === 'distanceSlider') { form.MaxDistance.value = event.target.value; drawLocation(); }
        drawWish();
        keepUnsent();
    });

    // Pointer events let the hour sliders work with a mouse and with a finger.
    document.addEventListener('pointerdown', event => {
        const handle = event.target.closest('.th');
        if (!handle) return;
        drag = handle;
        handle.setPointerCapture(event.pointerId);
        event.preventDefault();
    });
    document.addEventListener('pointermove', event => {
        if (!drag) return;
        const track = drag.closest('.track').getBoundingClientRect();
        moveHandle(drag, Math.round(FIRST_HOUR + (event.clientX - track.left) / track.width * (LAST_HOUR - FIRST_HOUR)));
    });
    document.addEventListener('pointerup', () => {
        if (drag) keepUnsent();
        drag = null;
    });
    document.addEventListener('keydown', event => {
        const handle = event.target.closest('.th');
        const change = { ArrowRight: 1, ArrowUp: 1, ArrowLeft: -1, ArrowDown: -1 }[event.key];
        if (!handle || !change) return;
        event.preventDefault();
        moveHandle(handle, Number(handle.getAttribute('aria-valuenow')) + change);
        keepUnsent();
    });

    // Going forward needs at least one day. Runs before gather-forms.js sends the form.
    document.addEventListener('submit', event => {
        if (event.target !== form || !('forward' in (event.submitter?.dataset ?? {}))) return;
        const days = dayCards();
        const outside = days.some(card => !one(`[data-day="${card.dataset.freeDay}"]:not(:disabled)`));
        if (days.length && !outside) {
            const wish = JSON.parse(sentAnswers).fields.Wishes;
            // The server reads a new text before the next step. That can take a few seconds.
            if (form.dataset.step === '5' && form.Wishes.value.trim() && form.Wishes.value !== wish) event.submitter.append(' · reading your words…');
            return;
        }
        event.preventDefault();
        let text = 'Choose at least one day and a valid time range.';
        if (form.dataset.step !== '1') text = 'Go back to Availability and choose at least one day and a valid time range.';
        if (outside) text = 'Choose availability within the room’s dates. Go back to Availability to remove any other days.';
        one('#prefError').textContent = text;
    }, true);

    window.addEventListener('popstate', () => location.reload());
    document.addEventListener('gather:updated', event => { if (event.detail.element.id === 'app') start(true); });
    start(false);
})();
