// application-wizard.js
/* The five-step application. Each step is short, and a live Gather card builds beside the form. */
(() => {
    'use strict';
    const { esc } = HubVisuals, store = HubStore, steps = ['You', 'Business', 'Details', 'Proof', 'Review'];

    // Which fields must be filled before moving on from each step.
    function requiredKeys(stepIndex, type) {
        if (stepIndex === 0) return ['owner', 'email', 'phone'];
        if (stepIndex === 1) return type.id === 'guide' ? ['city', 'whatsapp'] : ['business', 'city', 'area', 'mapLocation'];
        if (stepIndex === 2) return type.specifics.map(field => field.key);
        if (stepIndex === 3) return type.proof.map(field => field.key);
        return ['consent'];
    }
    function isFilled(key, draft) {
        const value = draft[key];
        if (key === 'whatsapp') return /^\+?[\d ()-]{9,20}$/.test(value || '') && String(value).replace(/\D/g, '').length >= 9;
        if (key === 'mapLocation') return Boolean(GatherPartnerLocation.url(value));
        if (key === 'email') return /^\S+@\S+\.\S+$/.test(value || '');
        return Array.isArray(value) ? value.length > 0 : Boolean(value);
    }

    function textField(label, key, draft, errors, placeholder = '') {
        return `<label class="field ${errors.includes(key) ? 'bad' : ''}"><span>${label}</span><input class="in" data-field="${key}" value="${esc(draft[key])}" placeholder="${esc(placeholder)}"><em>Please check this one</em></label>`;
    }
    function chipGroup(field, draft, errors) {
        const current = draft[field.key];
        const chips = field.options.map(option => {
            const on = field.multi ? (current || []).includes(option) : current === option;
            return `<button type="button" class="h-pick-chip ${on ? 'on' : ''}" data-pick="${field.key}" data-value="${esc(option)}">${esc(option)}</button>`;
        }).join('');
        return `<div class="field ${errors.includes(field.key) ? 'bad' : ''}"><span>${field.label}${field.multi ? ' <small>(pick any)</small>' : ''}</span><div class="h-chips">${chips}${["cuisine","category","languages","expertise","eventTypes"].includes(field.key)?`<button type="button" class="h-pick-chip" data-custom-draft="${field.key}">+ Other / add your own</button>`:""}</div><em>Pick at least one</em></div>`;
    }

    function cityField(d, e) {
        return `<label class="field ${e.includes('city') ? 'bad' : ''}"><span>City</span><select class="in" data-field="city"><option value="">Choose a city</option>${HubData.cities.map(city => `<option ${d.city === city ? 'selected' : ''}>${city}</option>`).join('')}</select><em>Please choose a city</em></label>`;
    }

    function stepBody(s, type) {
        const d = s.draft, e = s.errors;
        if (s.step === 0) return `<div class="hand">hi there</div><h2>First, who are you?</h2>${textField('Your full name', 'owner', d, e, 'Layla Haddad')}${textField('Email', 'email', d, e, 'you@business.com')}${textField('Phone', 'phone', d, e, '07 9000 0000')}`;
        if (s.step === 1 && type.id === 'guide') return `<h2>Where are you based?</h2>${textField('Public or business name (optional)', 'business', d, e, 'Leave empty to use your own name')}${cityField(d, e)}${textField('WhatsApp number','whatsapp',d,e,'e.g. +962 7 9000 0000')}`;
        if (s.step === 1) return `<div class="hand">nice to meet you</div><h2>Tell us about the place.</h2>${textField('Business name', 'business', d, e, 'What do groups call it?')}
            ${cityField(d, e)}
            ${textField('District or neighbourhood', 'area', d, e, 'e.g. Jabal Amman')}${textField('Street and building number', 'streetAddress', d, e, 'e.g. Rainbow Street, building 13')}${GatherPartnerLocation.field(d, e)}`;
        if (s.step === 2) return `<div class="hand">the fun part</div><h2>What makes you, you?</h2>${type.specifics.map(field => chipGroup(field, d, e)).join('')}`;
        if (s.step === 3) return `<div class="hand">just between us</div><h2>Quick verification.</h2><p class="h-private">Upload your documents for verification. Only you and Gather administrators can download them.</p>${type.proof.map(field => field.document ? GatherPartnerDocuments.field(field, d[field.key], e) : textField(field.label, field.key, d, e, field.ph)).join('')}`;
        const contact = [['Name', d.owner], ['Email', d.email], ['Phone', d.phone]];
        const address = [d.streetAddress, d.area, d.city].filter(Boolean).join(', ');
        const business = type.id === 'guide' ? [['Base city', d.city], ['WhatsApp', d.whatsapp]] : [['Name', d.business], ['Address', address], ['Google Maps', d.mapLocation ? 'Location added' : '']];
        const details = type.specifics.map(field => [field.label, [].concat(d[field.key] || []).join(', ')]);
        const proof = type.proof.map(field => [field.label, field.document ? d[field.key]?.name : d[field.key]]);
        const sections = [['Contact', contact], [type.id === 'guide' ? 'Guide contact' : 'Business', business], ['Listing details', details], ['Verification', proof]];
        return `<h2>Review your application</h2><div class="partner-review-groups">${sections.map(([title, items]) => `<section><h3>${esc(title)}</h3><dl class="h-review">${items.map(([label, value]) => `<dt>${esc(label)}</dt><dd>${esc(value)}</dd>`).join('')}</dl></section>`).join('')}</div>
            <label class="h-consent ${e.includes('consent') ? 'bad' : ''}"><input type="checkbox" data-field="consent" ${d.consent ? 'checked' : ''}> I confirm these details are accurate and agree to Gather's partner terms.</label>`;
    }

    function render(s) {
        const type = HubData.types[s.typeId];
        const dots = steps.map((name, index) => `<li class="${index < s.step ? 'done' : ''} ${index === s.step ? 'now' : ''}"><i></i>${name === 'Business' && type.id === 'guide' ? 'Contact' : name}</li>`).join('');
        const last = s.step === steps.length - 1;
        const wasEntering = s.enter; s.enter = false; // animate only when the step changes, not on error messages
        return `<section class="h-wizard" style="--tc:${type.color};--tc2:${type.color2}">
            <nav class="h-nav dark"><a class="h-brand" href="../home/home.html"><span class="mark"><i></i><i></i><i></i></span>Gather</a><button class="btn ghost" data-go="choose">Change type</button></nav>
            <div class="h-wiz-grid"><form class="h-form" novalidate><ol class="h-progress">${dots}</ol>
                <div class="h-step ${wasEntering ? 'enter' : ''}">${stepBody(s, type)}</div>
                <div class="h-actions">${s.step > 0 ? '<button type="button" class="btn ghost" data-nav="back">Back</button>' : '<span></span>'}
                    <button type="button" class="btn ${last ? 'y' : ''}" data-nav="next">${last ? 'Send my application' : 'Continue'}</button></div></form>
                <aside class="h-live-col"><div class="hand">this is how groups will see you</div><div id="liveCard" class="h-tilt">${HubLanding.listingCard(liveData(s), type, '★ New on Gather')}</div></aside></div></section>`;
    }
    const liveData = s => ({ business: s.typeId === 'guide' ? (s.draft.business || s.draft.owner) : s.draft.business, city: s.draft.city, details: Object.fromEntries(HubData.types[s.typeId].specifics.map(field => [field.key, s.draft[field.key]])) });

    const hub = document.querySelector('#hub');
    hub.addEventListener('input', event => {
        const field = event.target.closest('[data-field]');
        if (!field || store.state.view !== 'apply') return;
        store.state.draft[field.dataset.field] = field.type === 'checkbox' ? field.checked : field.value;
        const card = document.querySelector('#liveCard'); // update only the card so typing never loses focus
        if (card) card.innerHTML = HubLanding.listingCard(liveData(store.state), HubData.types[store.state.typeId], '★ New on Gather');
    });
    hub.addEventListener('click', event => {
        const s = store.state, chip = event.target.closest('[data-pick]'), nav = event.target.closest('[data-nav]');
        if (chip) {
            const field = HubData.types[s.typeId].specifics.find(item => item.key === chip.dataset.pick), value = chip.dataset.value;
            if (field.multi) { const list = s.draft[field.key] || []; s.draft[field.key] = list.includes(value) ? list.filter(item => item !== value) : [...list, value]; }
            else s.draft[field.key] = value;
            store.set({ errors: s.errors.filter(key => key !== field.key) });
        }
        if (!nav) return;
        if (nav.dataset.nav === 'back') return store.set({ step: s.step - 1, errors: [], enter: true });
        const type = HubData.types[s.typeId];
        const documentKeys = s.step === 3 ? type.proof.filter(field => field.document).map(field => field.key) : [];
        const missing = requiredKeys(s.step, type).filter(key => documentKeys.includes(key)
            ? !GatherPartnerDocuments.valid(s.draft[key]) : !isFilled(key, s.draft));
        if (missing.length) return store.set({ errors: missing });
        if (s.step === steps.length - 1) store.submitApplication();
        else store.set({ step: s.step + 1, errors: [], enter: true });
    });
    window.HubWizard = { render };
})();
