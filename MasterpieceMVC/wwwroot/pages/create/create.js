/* Create a Gather. The page contains two ordinary forms: one for a plan (4 steps) and one for an event (3 steps).
   This file shows one step at a time, keeps the ticket up to date and remembers a draft in this browser tab.
   The server checks every value again when a form is sent. */
(() => {
    'use strict';
    const DRAFT = 'gather.create.draft.v2';
    const planColours = ['var(--but)', 'var(--lil)', 'var(--mint)', 'var(--coral-l)'];
    const eventColours = ['var(--but)', 'var(--mint)', 'var(--lil)'];
    // Both forms ask for these, so switching between them keeps what was typed.
    const sharedFields = ['Name', 'City', 'CoverColor', 'StartDate'];

    let main, plan, event;
    let planStep = 1;
    let eventStep = 1;
    let busy = false;

    const isEvent = () => !event.hidden;
    const openForm = () => isEvent() ? event : plan;
    const isTrip = () => plan.GatherType.value === 'tourism';
    const selectedText = select => select.value || select === plan.Region ? select.selectedOptions[0]?.text ?? '' : '';

    /* ---------- dates ---------- */
    function addWeek(day) {
        if (!day) return '';
        const date = new Date(day + 'T00:00:00Z');
        date.setUTCDate(date.getUTCDate() + 7);
        return date.toISOString().slice(0, 10);
    }

    function dayText(day) {
        const date = new Date(day + 'T12:00:00');
        if (Number.isNaN(+date)) return 'Choose dates';
        return new Intl.DateTimeFormat('en-GB', { weekday: 'short', day: 'numeric', month: 'short' }).format(date);
    }

    /* ---------- the ticket, the map and the review ---------- */
    function show(form, name, text) {
        form.querySelectorAll(`[data-show="${name}"]`).forEach(element => { element.textContent = text; });
    }

    function updateTicket() {
        const card = plan.querySelector('.tcard.on');
        const place = isTrip() ? selectedText(plan.Region) : plan.City.value;
        const area = plan.Area.value.trim();
        show(plan, 'name', plan.Name.value || 'Untitled Gather');
        show(plan, 'note', plan.Note.value.trim());
        show(plan, 'type', card.querySelector('h3').textContent);
        show(plan, 'typeAndCity', [card.querySelector('h3').textContent, place].filter(Boolean).join(' · '));
        show(plan, 'dates', dayText(plan.StartDate.value) + ' – ' + dayText(plan.EndDate.value));
        show(plan, 'place', [place, area].filter(Boolean).join(' · '));
        show(plan, 'shortPlace', area.split(',')[0].trim() || place);

        const cover = plan.querySelector('[data-cover].on');
        const ticket = document.querySelector('#tkt');
        ticket.style.background = cover.dataset.cover;
        ticket.style.color = cover.dataset.light ? 'var(--ink)' : '';
        ticket.querySelector('svg').replaceWith(card.querySelector('.ck + div > svg').cloneNode(true));
    }

    // The map and the event review are only seen after a step, so they are filled when a step opens.
    function fillStep() {
        updateTicket();
        const place = isTrip() ? selectedText(plan.Region) : plan.City.value;
        const inAmman = place === 'Amman';
        plan.querySelector('[data-amman]').toggleAttribute('hidden', !inAmman);
        show(plan, 'mapCity', inAmman ? '' : place.toUpperCase());
        show(plan, 'spot', plan.Area.value.split(',')[0] || place);
        const spot = plan.querySelector('[data-show="spot"]');
        spot.hidden = !spot.textContent;

        show(event, 'occasion', event.Occasion.value);
        show(event, 'name', event.Name.value);
        show(event, 'city', [event.City.value, event.Area.value.trim()].filter(Boolean).join(' · '));
        show(event, 'time', event.EventTime.value);
        show(event, 'day', dayText(event.StartDate.value));
        show(event, 'budget', Number(event.EventBudget.value).toLocaleString('en-GB') + ' JD');
        show(event, 'guests', Number(event.GuestCount.value));
    }

    /* ---------- choices ---------- */
    function mark(buttons, isChosen) {
        buttons.forEach(button => {
            button.classList.toggle('on', isChosen(button));
            button.setAttribute('aria-pressed', String(isChosen(button)));
        });
    }

    function showChoices() {
        mark(plan.querySelectorAll('[data-type]'), button => button.dataset.type === plan.GatherType.value);
        mark(plan.querySelectorAll('[data-cover]'), button => button.dataset.cover === plan.CoverColor.value);
        mark(event.querySelectorAll('[data-occasion]'), button => button.dataset.occasion === event.Occasion.value);
        // A trip asks for a region and may add a guide; every other plan asks for a city.
        plan.querySelectorAll('[data-trip-only]').forEach(element => { element.hidden = !isTrip(); });
        plan.querySelectorAll('[data-city-only]').forEach(element => { element.hidden = isTrip(); });
        plan.querySelectorAll('[data-activity-only]').forEach(element => { element.hidden = plan.GatherType.value !== 'activity'; });
        const area = plan.Area;
        area.dataset.cityPlaceholder ||= area.placeholder;
        area.placeholder = isTrip() ? area.dataset.tripPlaceholder : area.dataset.cityPlaceholder;
    }

    function chooseType(type) {
        const wasTrip = isTrip();
        plan.GatherType.value = type;
        if (isTrip() && !wasTrip) {
            plan.Area.value ||= plan.City.value;
            plan.City.value = '';
        }
        if (!isTrip() && wasTrip) {
            plan.Area.value = '';
        }
    }

    function openEvent() {
        copyShared(plan, event);
        event.EndDate.value = event.StartDate.value;
        eventStep = 1;
        plan.hidden = true;
        event.hidden = false;
    }

    function leaveEvent() {
        copyShared(event, plan);
        if (plan.EndDate.value < plan.StartDate.value) plan.EndDate.value = addWeek(plan.StartDate.value);
        event.hidden = true;
        plan.hidden = false;
        if (isTrip()) chooseType('restaurant'); else plan.GatherType.value = 'restaurant';
        planStep = plan.Name.value.trim() ? 2 : 1;
        history.replaceState(null, '', '?type=restaurant#step-' + planStep);
    }

    function copyShared(from, to) {
        for (const name of sharedFields) to[name].value = from[name].value;
    }

    /* ---------- steps ---------- */
    function showStep() {
        const form = openForm();
        const step = isEvent() ? eventStep : planStep;
        const last = isEvent() ? 3 : 4;
        form.querySelectorAll('[data-step]').forEach(part => { part.hidden = Number(part.dataset.step) !== step; });
        form.querySelector('[data-next]').hidden = step === last;
        form.querySelector('[data-create]').hidden = step !== last;
        const colour = (isEvent() ? eventColours : planColours)[step - 1];
        if (isEvent()) {
            form.style.background = colour;
            form.style.setProperty('--bgf', colour);
            form.querySelector('[data-back-text]').textContent = step === 1 ? 'Other plans' : 'Back';
            form.querySelectorAll('.ln').forEach((line, index) => line.classList.toggle('done', index + 1 < step));
        } else {
            // The step "Type" always opens on its first tab, not on the list of guides.
            form.querySelector('#planningPreferencesTab').click();
            form.querySelector('.cmain').style.background = colour;
            form.querySelector('[data-back]').textContent = step === 1 ? 'Cancel' : 'Back';
        }
        showProgress(form, step);
        showError('');
        showChoices();
        fillStep();
    }

    // The numbers above the form: a tick for finished steps.
    function showProgress(form, step) {
        const now = isEvent() ? 'now' : 'on';
        form.querySelectorAll('.steprail > span, .pfpath .nd').forEach((node, index) => {
            const number = index + 1;
            node.classList.toggle(now, number === step);
            node.classList.toggle('done', number < step);
            if (number === step) node.setAttribute('aria-current', 'step');
            else if (isEvent()) node.removeAttribute('aria-current');
            else node.setAttribute('aria-current', 'false');
            const badge = node.querySelector('b');
            if (number < step) badge.replaceChildren(document.querySelector('#doneIcon').content.cloneNode(true));
            else badge.textContent = number;
        });
    }

    function openStep() {
        // A step has its colours at once: nothing fades from the step before.
        document.body.classList.add('stepChanging');
        requestAnimationFrame(() => requestAnimationFrame(() => document.body.classList.remove('stepChanging')));
        showStep();
        saveDraft();
        window.scrollTo({ top: 0, behavior: 'instant' });
        openForm().querySelector('[data-step]:not([hidden]) h1').focus({ preventScroll: isEvent() });
    }

    // The three strips cover the page while the layout changes.
    async function openWithTransition(change) {
        busy = true;
        try {
            await window.GatherMotion.transition(() => { change(); openStep(); });
        } finally {
            busy = false;
        }
    }

    function goPlanStep(next) {
        planStep = next;
        location.hash = 'step-' + next;
        openStep();
    }

    const stepInAddress = () => Math.max(1, Math.min(4, Number(location.hash.replace('#step-', '')) || 1));

    /* ---------- checks before the next step ---------- */
    function showError(message, field) {
        openForm().querySelector('.createError').textContent = message;
        field?.focus();
        return false;
    }

    function basicsAreValid(form) {
        return form.Name.value.trim() ? true : showError('Give your Gather a name first.', form.Name);
    }

    function planDatesAreValid() {
        const { City, StartDate, EndDate } = plan;
        if (!isTrip() && !City.value) return showError('Choose a city.', City);
        if (!StartDate.value || StartDate.value < StartDate.min) return showError('The start date can’t be in the past.', StartDate);
        if (!EndDate.value || EndDate.value < StartDate.value) return showError('Choose an end date on or after the start date.', EndDate);
        return true;
    }

    function eventBriefIsValid() {
        const { City, StartDate, EventTime, EventBudget, GuestCount } = event;
        const guests = Number(GuestCount.value);
        const valid = City.value && StartDate.value && StartDate.value >= StartDate.min && Number(EventBudget.value) > 0 &&
            Number.isInteger(guests) && guests >= 1 && guests <= 1000 && EventTime.value;
        return valid || showError('Choose a city, an upcoming date, a start time, a budget greater than zero and 1–1000 guests.');
    }

    function planStepIsValid(step) {
        if (step === 1) return basicsAreValid(plan);
        return step === 3 ? planDatesAreValid() : true;
    }

    /* ---------- the draft of this browser tab ---------- */
    const values = form => Object.fromEntries([...new FormData(form)].filter(([name]) => !['sentence', '__RequestVerificationToken'].includes(name)));

    function saveDraft() {
        window.GatherPreviewState.setItem(DRAFT, JSON.stringify({ isEvent: isEvent(), plan: values(plan), event: values(event) }));
    }

    function readDraft() {
        try { return JSON.parse(window.GatherPreviewState.getItem(DRAFT)); } catch { return null; }
    }

    function fill(form, saved) {
        for (const [name, value] of Object.entries(saved)) {
            const field = form.elements[name];
            if (field?.type === 'checkbox') field.checked = true;
            else if (field) field.value = value;
        }
    }

    function restoreDraft(draft) {
        if (!draft) return;
        fill(plan, draft.plan);
        fill(event, draft.event);
        event.hidden = !draft.isEvent;
        plan.hidden = draft.isEvent;
        // "Plan a trip" on another page wins over the type in the draft.
        const type = new URLSearchParams(location.search).get('type');
        if (type === 'other' && !draft.isEvent) openEvent();
        else if (['restaurant', 'activity', 'tourism'].includes(type)) {
            if (draft.isEvent) { copyShared(event, plan); event.hidden = true; plan.hidden = false; }
            chooseType(type);
        }
    }

    /* ---------- start, and again after "Fill the form" ---------- */
    function start(isFirstTime) {
        main = document.querySelector('#app');
        plan = document.querySelector('#planForm');
        event = document.querySelector('#eventForm');
        const guides = document.querySelector('#createGuides');
        plan.querySelector('[data-guides-here]').replaceWith(...guides.children);
        guides.remove();

        const draft = readDraft();
        const message = openForm().querySelector('.createError').textContent;
        if (isFirstTime && main.dataset.new === 'true') {
            restoreDraft(draft);
            planStep = plan.Name.value.trim() ? stepInAddress() : 1;
        } else {
            // The server's values win; only the form that was not sent continues its draft.
            if (draft) fill(isEvent() ? plan : event, isEvent() ? draft.plan : draft.event);
            planStep = eventStep = 1;
            if (location.hash) history.replaceState(null, '', location.pathname + location.search);
        }
        plan.EndDate.min = plan.StartDate.value;
        showStep();
        if (!isFirstTime) saveDraft();
        if (message) showError(message);
    }

    /* ---------- events ---------- */
    document.addEventListener('input', ({ target }) => {
        const form = target.form;
        if (form !== plan && form !== event || target.name === 'sentence') return;
        if (form === event) event.EndDate.value = event.StartDate.value;
        saveDraft();
        updateTicket();
        showError('');
    });

    // The end date follows the start date until the person chooses another one.
    let oldStart = '';
    document.addEventListener('focusin', ({ target }) => { if (target === plan.StartDate) oldStart = target.value; });
    document.addEventListener('input', ({ target }) => {
        if (target !== plan.StartDate) return;
        const { StartDate, EndDate } = plan;
        if (EndDate.value === addWeek(oldStart) || EndDate.value < StartDate.value) EndDate.value = addWeek(StartDate.value);
        EndDate.min = StartDate.value;
        oldStart = StartDate.value;
        saveDraft();
        updateTicket();
    });

    document.addEventListener('click', click => {
        const button = click.target.closest('#planForm button, #eventForm button, [data-leave-event]');
        if (!button || busy) return;
        const data = button.dataset;
        if (data.cover) { plan.CoverColor.value = event.CoverColor.value = data.cover; showStep(); saveDraft(); }
        if (data.occasion) { event.Occasion.value = data.occasion; showStep(); saveDraft(); }
        if (data.type === 'other') openWithTransition(openEvent);
        else if (data.type) { chooseType(data.type); showStep(); saveDraft(); }
        if ('next' in data) next();
        if ('back' in data) back();
        if ('editEvent' in data) openWithTransition(() => { eventStep = 1; });
        if ('leaveEvent' in data) { click.preventDefault(); openWithTransition(leaveEvent); }
    });

    function next() {
        if (isEvent()) {
            if (eventStep === 1 ? basicsAreValid(event) : eventBriefIsValid()) openWithTransition(() => { eventStep++; });
        } else if (planStepIsValid(planStep)) goPlanStep(planStep + 1);
    }

    function back() {
        if (isEvent()) openWithTransition(eventStep === 1 ? leaveEvent : () => { eventStep--; });
        else if (planStep === 1) window.GatherMotion.navigate('/Dashboard');
        else goPlanStep(planStep - 1);
    }

    // Enter in a text field must not send a half-finished form.
    document.addEventListener('keydown', key => {
        if (key.key === 'Enter' && key.target.matches('#planForm input, #eventForm input')) key.preventDefault();
    });

    document.addEventListener('submit', submit => {
        const form = submit.target;
        if (form !== plan && form !== event || submit.submitter?.dataset.swap) return;
        submit.preventDefault();
        if (busy || !basicsAreValid(form) || !(form === event ? eventBriefIsValid() : planDatesAreValid())) return;
        busy = true;
        submit.submitter.disabled = true;
        window.GatherMotion.confetti(70);
        window.GatherMotion.submit(form);
    });

    window.addEventListener('hashchange', () => {
        if (isEvent()) return;
        const step = stepInAddress();
        if (step === planStep || (step > planStep && !planStepIsValid(planStep))) return;
        planStep = step;
        showStep();
    });

    // Back in the browser after creating: the form is usable again.
    window.addEventListener('pageshow', page => {
        if (!page.persisted) return;
        busy = false;
        openForm().querySelector('[data-create]').disabled = false;
        showStep();
    });
    document.addEventListener('gather:updated', update => { if (update.detail.element.id === 'app') start(false); });
    start(true);
})();
