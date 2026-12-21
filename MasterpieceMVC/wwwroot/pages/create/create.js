/* Gather Create: view and temporary form state. */
(() => {
    'use strict';
    const today = new Intl.DateTimeFormat('en-CA', {
        timeZone: 'Asia/Amman',
        year: 'numeric',
        month: '2-digit',
        day: '2-digit'
    }).format(new Date());
    function suggestedEndDate(start) {
        if (!start) return '';
        const date = new Date(start + 'T00:00:00Z');
        date.setUTCDate(date.getUTCDate() + 7);
        return date.toISOString().slice(0, 10);
    }
    const formatDate = value => {
        const date = new Date(value + 'T12:00:00');
        if (Number.isNaN(+date)) {
            return 'Choose dates';
        } else {
            return new Intl.DateTimeFormat('en-GB', {
                  weekday: 'short',
                  day: 'numeric',
                  month: 'short'
              }).format(date);
        }
    };
    let saved = null;
    try { saved = JSON.parse(window.GatherPreviewState.getItem('gather.create.draft.v1')); } catch (error) { /* use defaults */ }
    const defaults = {
        name: 'Weekend with the crew',
        note: '',
        type: 'restaurant',
        cover: '#3347FF',
        // Batch 12: the manager chooses the city (it decides which places can be suggested). Event rooms keep Amman.
        city: '',
        area: '',
        startDate: today,
        endDate: suggestedEndDate(today),
        customEndDate: false,
        planningStage:'Starting from scratch', occasion:'Birthday', support:'Full planning', totalBudget:null, groupSize:null, guide:false
    };
    const requestedType = new URLSearchParams(location.search).get('type');
    const typeFromCard = ['restaurant','activity','tourism','other'].includes(requestedType) ? { type: requestedType } : {};
    const pageState = { create: { ...defaults, ...saved, ...typeFromCard } };
    const draft = pageState.create;
    draft.customEndDate = saved?.customEndDate ?? Boolean(saved?.endDate && saved.endDate !== saved.startDate);
    if (!draft.customEndDate && draft.type !== 'other') draft.endDate = suggestedEndDate(draft.startDate);

    const coverColors = ['#3347FF', '#FF6A4D', '#8CE7C0', '#FFE17A', '#C9C2FF', '#0E1630'];
    const coverChoices = coverColors;
    const coverColorNames = {
        '#3347FF': 'Cobalt blue',
        '#FF6A4D': 'Coral',
        '#8CE7C0': 'Mint',
        '#FFE17A': 'Yellow',
        '#C9C2FF': 'Lavender',
        '#0E1630': 'Ink'
    };
    const creationSteps = ['Basics', 'Type', 'When & where', 'Review'];
    let projectData,
        people,
        gatherTypes,
        renderPage,
        updateTicket,
        step = 1,
        busy = false;
    let eventStep = 1;
    const content = document.querySelector('#app');
    const readStep = () =>
        Math.max(1, Math.min(4, Number(location.hash.replace('#step-', '')) || 1));
    const saveChanges = () => window.GatherPreviewState.setItem('gather.create.draft.v1', JSON.stringify(pageState.create));
    function error(message) {
        const node = document.querySelector('#createError');
        if (node) node.textContent = message;
    }
    // Page labels → the values CreateRoomViewModel accepts.
    const regionValues = { 'North Jordan': 'north', 'Central Jordan': 'central', 'South Jordan': 'south', 'Anywhere in Jordan': '' };
    const planningStageValues = { 'Starting from scratch': 'scratch', 'Venue already chosen': 'venue_chosen', 'Finishing touches': 'finishing' };
    const supportValues = { 'Full planning': 'full', 'Venue & setup': 'venue_setup', 'Decorations & styling': 'decorations', 'Space only': 'space_only' };

    /** A hidden form with one field per CreateRoomViewModel property, posted to RoomsController.Create. */
    function createRoomForm(draft) {
        const isTrip = draft.type === 'tourism';
        const isEvent = draft.type === 'other';
        const fields = {
            Name: (draft.name || '').trim(),
            GatherType: draft.type,
            // Trips choose a region; every other type chooses a city.
            City: isTrip ? '' : draft.city || '',
            Region: isTrip ? regionValues[draft.city] ?? '' : '',
            // The event steps don't ask for an area or a note.
            Area: isEvent ? '' : (draft.area || '').trim(),
            Note: isEvent ? '' : (draft.note || '').trim(),
            CoverColor: draft.cover,
            StartDate: draft.startDate,
            EndDate: isEvent ? draft.startDate : draft.endDate,
            WantsGuide: String(isTrip && Boolean(draft.guide)),
            Occasion: isEvent ? draft.occasion || '' : '',
            EventBudget: isEvent ? String(draft.totalBudget ?? '') : '',
            GuestCount: isEvent ? String(draft.groupSize ?? '') : '',
            PlanningStage: isEvent ? planningStageValues[draft.planningStage] || '' : '',
            Support: isEvent ? supportValues[draft.support] || '' : '',
            __RequestVerificationToken: document.querySelector('meta[name="gather-antiforgery"]')?.content || ''
        };
        const form = document.createElement('form');
        form.method = 'post';
        form.action = '/pages/create/create.html';
        form.hidden = true;
        for (const [name, value] of Object.entries(fields)) {
            const input = document.createElement('input');
            input.type = 'hidden';
            input.name = name;
            input.value = value ?? '';
            form.append(input);
        }
        document.body.append(form);
        return form;
    }

    function valid(currentRoom) {
        const creationForm = pageState.create;
        if (creationForm.type === 'other') {
            creationForm.endDate = creationForm.startDate;
            if (currentRoom === 3 && (!creationForm.startDate || creationForm.startDate < today || !Number.isFinite(creationForm.totalBudget) || creationForm.totalBudget <= 0
                || !Number.isInteger(creationForm.groupSize) || creationForm.groupSize < 1 || creationForm.groupSize > 100 || !CITIES.includes(creationForm.city))) {
                error('Choose a city, an upcoming date, a budget greater than zero and 1–100 guests.');
                return false;
            }
        }
        if (currentRoom === 1 && !creationForm.name.trim()) {
            error('Give your Gather a name first.');
            document.querySelector('#cname')?.focus();
            return false;
        }
        if (currentRoom === 3 && creationForm.type !== 'other' && !creationForm.city) {
            error(creationForm.type === 'tourism' ? 'Choose a region.' : 'Choose a city.');
            document.querySelector('#ccity')?.focus();
            return false;
        }
        if (currentRoom === 3 && (!creationForm.startDate || creationForm.startDate < today)) {
            error('The start date can’t be in the past.');
            document.querySelector('#cfrom')?.focus();
            return false;
        }
        if (currentRoom === 3 && (!creationForm.startDate || !creationForm.endDate || creationForm.endDate < creationForm.startDate)) {
            error('Choose an end date on or after the start date.');
            document.querySelector('#cto')?.focus();
            return false;
        }
        return true;
    }
    function goStep(next) {
        step = next;
        location.hash = 'step-' + step;
        renderPage();
        window.scrollTo({ top: 0, behavior: 'instant' });
        document.querySelector('.cbody h1')?.focus();
    }
    async function loadNavbar() {
        const nav = document.querySelector('#dashboardNavbarTemplate').content.querySelector('.dashboardNavbar').cloneNode(true);
        // Creating a room is not one of the four sections: no link is active, the "+ New Gather" button is.
        nav.querySelectorAll('.dashboardNavLinks a').forEach(link => {
            link.classList.remove('active');
            link.removeAttribute('aria-current');
        });
        nav.querySelector('.dashboardCreateButton')?.setAttribute('aria-current', 'page');
        document.querySelector('#dashboardNavbar').replaceChildren(nav);
    }
    async function initializePage() {
        try {
            // Types, stages and photos are design data; the person is the signed-in user.
            response = await fetch('/design-data.json', {
                headers: { Accept: 'application/json' }
            });
            if (!response.ok) throw Error('Design data could not load');
            projectData = await response.json();
            const me = window.gatherCurrentUser;
            people = { me: { id: 'me', name: me?.name || 'You', c: 0 } };
            gatherTypes = projectData.types;
            if (!gatherTypes[pageState.create.type]) pageState.create.type = 'restaurant';
            if (!coverColors.includes(pageState.create.cover)) pageState.create.cover = defaults.cover;

            configurePageHelpers();
            configureIconPaths();
            configurePhotoCatalog();
            await configurePageRendering();
            // The server sent the form back (TempData["CreateError"]): show its message on step 1.
            const serverError = content.dataset.createError;
            if (serverError) {
                step = 1;
                eventStep = 1;
                if (location.hash) history.replaceState(null, '', location.pathname + location.search);
                renderPage();
                error(serverError);
            }
        } catch (error2) {
            console.error(error2);
            content.innerHTML =
                '<div class="page wide"><h1 style="font-size:3rem">Create a Gather</h1><p class="mt24" role="alert">We couldn’t load the Gather data. Please try again.</p><button class="btn mt24" data-retry>Try again</button></div>';
        }
    }
    // Page-local values are assigned by startup sections in their original order.
    let response, queryElement, queryElements, escapeHtml;
    let initials, clamp, getPageContent, iconPaths;
    let icon, photoCatalog, fallbackArtwork, unsplashUrl;
    let person, renderAvatar, renderAvatarStack, createMemberRecord;
    let sticker;

    function artSvg(kind) {
        return `<svg viewBox="0 0 400 300" preserveAspectRatio="xMidYMid slice" aria-hidden="true">${fallbackArtwork[kind] || fallbackArtwork.hills}</svg>`;
    }

    function photo(key, options = {}) {
        const photoDetails = photoCatalog[key] || photoCatalog.hike1;
        const [id, kind, gradientStart, gradientEnd, backgroundPosition, zoom] = photoDetails;
        const className = options.cls || '';
        const width = options.w || 800;
        const providerImage = window.GatherProviders.photoURL(key);
        const local = id === 'LOCAL' && !providerImage;
        return `<div class="ph ${className} ${local ? 'local' : ''}" style="--g1:${gradientStart};--g2:${gradientEnd};${local ? `--local:var(--hero);--bp:${backgroundPosition};--zoom:${zoom};` : ''}${options.style || ''}"${options.attr ? ' ' + options.attr : ''}>
   ${local ? '' : `<div class="art">${artSvg(kind)}</div>`}
   ${local ? '' : `<img src="${providerImage || unsplashUrl(id, width)}" alt="${escapeHtml(options.alt || '')}" loading="lazy" onload="this.classList.add('ok')" onerror="this.remove()">`}${options.inner || ''}</div>`;
    }

    function mapSvg(options = {}) {
        const width = options.w || 600,
            host = options.h || 400;
        const pins = options.pins || [];
        const rad = options.radius;
        const center = options.center || [width * 0.5, host * 0.5];
        return `<svg viewBox="0 0 ${width} ${host}" preserveAspectRatio="xMidYMid slice" aria-hidden="true">
   <rect width="${width}" height="${host}" fill="#E9EFFA"/>
   <path d="M-20 ${host * 0.78}C${width * 0.2} ${host * 0.62} ${width * 0.35} ${host * 0.9} ${width * 0.6} ${host * 0.8}S${width * 0.9} ${host * 0.6} ${width + 20} ${host * 0.7}V${host + 20}H-20z" fill="#CFE0F7"/>
   <g fill="#CDEEDD"><rect x="${width * 0.08}" y="${host * 0.12}" width="${width * 0.18}" height="${host * 0.2}" rx="26"/><rect x="${width * 0.72}" y="${host * 0.5}" width="${width * 0.2}" height="${host * 0.16}" rx="26"/><circle cx="${width * 0.45}" cy="${host * 0.2}" r="${host * 0.08}"/></g>
   <g stroke="#fff" stroke-width="16" stroke-linecap="round" fill="none"><path d="M0 ${host * 0.35}H${width}"/><path d="M0 ${host * 0.62}C${width * 0.3} ${host * 0.55} ${width * 0.6} ${host * 0.7} ${width} ${host * 0.58}"/><path d="M${width * 0.3} 0V${host}"/><path d="M${width * 0.68} 0C${width * 0.7} ${host * 0.4} ${width * 0.62} ${host * 0.6} ${width * 0.66} ${host}"/></g>
   <g stroke="#FFE9A0" stroke-width="9" stroke-linecap="round" fill="none"><path d="M${width * 0.12} ${host * 0.05}C${width * 0.3} ${host * 0.3} ${width * 0.6} ${host * 0.4} ${width * 0.9} ${host * 0.3}"/></g>
   <g stroke="#fff" stroke-width="5" fill="none"><path d="M${width * 0.5} 0V${host}"/><path d="M0 ${host * 0.2}H${width}"/><path d="M0 ${host * 0.5}H${width}"/><path d="M${width * 0.15} 0V${host}"/><path d="M${width * 0.85} 0V${host}"/></g>
   ${(options.labels || []).map(l => `<text x="${l[1]}" y="${l[2]}" font-family="Instrument Sans,sans-serif" font-weight="700" font-size="${l[3] || 13}" letter-spacing="1.5" fill="#6a7596" opacity=".8">${l[0]}</text>`).join('')}
   ${rad ? `<circle class="mapr" cx="${center[0]}" cy="${center[1]}" r="${rad}" fill="#3347FF" fill-opacity=".14" stroke="#3347FF" stroke-width="3" stroke-dasharray="9 8" style="transition:r .5s var(--ease)"/>` : ''}
   ${options.route ? `<path class="rt" d="${options.route}" fill="none" stroke="#3347FF" stroke-width="6" stroke-linecap="round" stroke-dasharray="1 14" style="--len:900"/>` : ''}
   ${pins.map((preference, index) => `<g class="marker" style="animation-delay:${0.3 + index * 0.18}s;transform-origin:${preference[0]}px ${preference[1]}px"><circle cx="${preference[0]}" cy="${preference[1] + 2}" r="${preference[3] || 17}" fill="#0e1630" opacity=".15"/><path d="M${preference[0]} ${preference[1]}c-14-16-22-26-22-38a22 22 0 0 1 44 0c0 12-8 22-22 38z" transform="translate(0 0)" fill="${preference[2] || '#FF6A4D'}" stroke="#fff" stroke-width="3"/><circle cx="${preference[0]}" cy="${preference[1] - 38}" r="8" fill="#fff"/>${preference[4] ? `<text x="${preference[0]}" y="${preference[1] - 34}" text-anchor="middle" font-family="Bricolage Grotesque" font-weight="800" font-size="12" fill="#0e1630">${preference[4]}</text>` : ''}</g>`).join('')}
  </svg>`;
    }

    function createTicket() {
        const creationForm = pageState.create,
            target = gatherTypes[creationForm.type];
        return `<div class="tick" style="background:${creationForm.cover}${['#FFE17A', '#8CE7C0', '#C9C2FF'].includes(creationForm.cover) ? ';color:var(--ink)' : ''}" id="tkt"><div class="row sp"><span class="cap" style="opacity:.8">Gather · new plan</span>${icon(target.ic)}</div>
   <h3 style="font-size:2.1rem;margin:18px 0 6px;min-height:2.2em" id="tk-name">${escapeHtml(creationForm.name || 'Untitled Gather')}</h3><p class="sm" style="opacity:.85">${target.short} · ${escapeHtml(creationForm.city)}</p>
   <div class="perf"></div><div class="row sp"><div><div class="cap" style="opacity:.7;font-size:10px">When</div><b class="d" style="font-size:1.3rem">${escapeHtml(creationForm.from)} – ${escapeHtml(creationForm.to)}</b></div><div><div class="cap" style="opacity:.7;font-size:10px">Where</div><b class="d" style="font-size:1.3rem">${escapeHtml(placeLabel(creationForm, true))}</b></div></div><div class="bars"></div></div>`;
    }

    function createEventView() {
        const form = pageState.create;
        const labels = ['The occasion', 'Date & budget', 'Review'];
        const backgrounds = ['var(--but)', 'var(--mint)', 'var(--lil)'];
        const types = ['Birthday', 'Graduation', 'Wedding', 'Engagement', 'Family gathering', 'Study session', 'Other celebration'];
        const photos = ['terrace', 'friends2', 'platter', 'picnic', 'mezze', 'museum2', 'skyline'];
        let body;
        if (eventStep === 1) body = `<div class="cap">Step 1 of 3</div><h1 class="pfq">What are we celebrating?</h1><p class="pfsub">Give your event a name, then pick the occasion.</p>
            <label class="field event-name-field"><span>Event name</span><input class="in" id="cname" autocomplete="off" required maxlength="100" value="${escapeHtml(form.name)}" placeholder="Something worth celebrating"></label>
            <div class="event-type-grid" role="group" aria-label="Event type">${types.map((type,index)=>`<button type="button" class="event-type-card ${form.occasion===type?'on':''}" data-act="eventtype" data-value="${type}" aria-pressed="${form.occasion===type}"><img src="../../assets/img/providers/${photos[index]}.jpg" alt=""><span class="event-type-check" aria-hidden="true">${icon('check')}</span><span>${type}</span></button>`).join('')}</div>`;
        if (eventStep === 2) body = `<div class="cap">Step 2 of 3</div><h1 class="pfq">When, and how much?</h1><p class="pfsub">A date to save and a total budget for the event managers to work with.</p>
            <div class="event-practical-grid"><section><label class="field"><span>City</span><select class="in" id="ccity" required><option value="" disabled ${form.city ? '' : 'selected'}>Choose a city</option>${CITIES.map(item => `<option ${item === form.city ? 'selected' : ''}>${item}</option>`).join('')}</select></label>
            <label class="field event-date-field mt16"><span>Event date</span><input class="in" id="cfrom" type="date" min="${today}" required value="${escapeHtml(form.startDate)}"></label>
            <label class="event-budget-field" for="ctotal"><span class="cap">Your total budget</span><span class="event-budget-number"><input id="ctotal" type="number" min="1" step="1" required value="${form.totalBudget ?? ''}" placeholder="0" aria-label="Total event budget in JD"><small>JD<br>total</small></span></label>
            <label class="field mt16" for="csize"><span>How many guests?</span><input class="in" id="csize" type="number" min="1" max="100" step="1" required value="${form.groupSize ?? ''}" placeholder="e.g. 12"></label></section>
            <aside class="card event-budget-note"><span class="chip lil">Made for your group</span><h2>A few good possibilities.</h2><p>Every published event manager gets the same brief. They send their prices and what's included.</p><div class="row g8">${icon('wallet')}<span>Offers within your budget come first.</span></div></aside></div>`;
        if (eventStep === 3) body = `<div class="cap">Step 3 of 3</div><h1 class="pfq">Looks right?</h1><p class="pfsub">One last look. Then let the event managers bring you a few good offers.</p>
            <section class="card event-review-card"><div class="row sp w"><span class="chip but">${escapeHtml(form.occasion)}</span><span class="cap">Your event brief</span></div><h2>${escapeHtml(form.name)}</h2><div class="event-review-details"><div><span>Where</span><b>${escapeHtml(form.city)}</b></div><div><span>When</span><b>${escapeHtml(formatDate(form.startDate))}</b></div><div><span>Total budget</span><b>${Number(form.totalBudget).toLocaleString('en-GB')} JD</b></div><div><span>Guests</span><b>${Number(form.groupSize)}</b></div></div><p>One request goes to every published event manager. Compare the offers they send; as the organiser, you accept one.</p><button type="button" class="provider-open" data-act="eventedit">Edit details ${icon('edit')}</button></section>`;
        return `<div class="event-request-page event-preferences" style="background:${backgrounds[eventStep-1]};--bgf:${backgrounds[eventStep-1]}"><div class="pftop"><a class="chip" href="create.html?type=restaurant#step-2">${icon('x')}Exit</a><nav class="pfpath" aria-label="Event request progress">${labels.map((label,index)=>`${index?'<span class="ln '+(index<eventStep?'done':'')+'"><i></i></span>':''}<span class="nd ${index+1===eventStep?'now':index+1<eventStep?'done':''}" ${index+1===eventStep?'aria-current="step"':''}><b>${index+1<eventStep?icon('check'):index+1}</b><span>${label}</span></span>`).join('')}</nav><span class="chip sm event-progress-name">New event</span></div>
            <div class="pfbody">${body}<p id="createError" class="createError" role="alert"></p></div><div class="pffoot"><button class="btn w" data-act="eventback">${icon('back')}${eventStep===1?'Other plans':'Back'}</button>${eventStep===3?'<button class="btn k l" data-act="ccreate">Send event request '+icon('check')+'</button>':'<button class="btn k l" data-act="eventnext">Continue '+icon('arrow')+'</button>'}</div></div>`;
    }

    // C07: "Describe your plan" fills the form for the user to check. Nothing is created until they press Create.
    let describeMessage = '';
    function describeBox() {
        return `<div class="card describePlan" style="padding:18px;margin-bottom:24px"><label class="field"><span>Describe your plan <small class="mut">(optional)</small></span>
            <textarea class="in" id="cdescribe" rows="2" maxlength="300" placeholder="Dinner for 6 next Friday in Amman under 15 JD, one vegetarian"></textarea></label>
            <div class="row g8 w mt8"><button class="btn s" type="button" data-act="cdescribe">Fill the form</button><span class="sm" role="status">${escapeHtml(describeMessage)}</span></div></div>`;
    }

    async function describePlan(button) {
        const text = content.querySelector('#cdescribe')?.value.trim() || '';
        if (!text) { describeMessage = 'Write a sentence first.'; return renderPage(); }
        button.disabled = true;
        let read;
        try { read = await window.gatherPost('/api/ai/plan-sentence', { text }); }
        catch (failure) { describeMessage = failure.message || 'Couldn’t read that. Fill the form yourself.'; return renderPage(); }
        const form = pageState.create, filled = [];
        if (read.name) { form.name = read.name; filled.push('name'); }
        if (read.notes) { form.note = read.notes; filled.push('note'); }
        if (read.gatherType && read.gatherType !== 'other') { form.type = read.gatherType; filled.push('type'); }
        if (read.city && form.type !== 'tourism' && CITIES.includes(read.city)) { form.city = read.city; filled.push('city'); }
        if (read.startDate) { form.startDate = read.startDate; form.endDate = read.endDate || read.startDate; form.customEndDate = true; filled.push('dates'); }
        const extra = [read.gatherType === 'other' ? 'It sounds like an event: choose Event in step 2.' : '',
            read.budgetHint ? `Budget about ${read.budgetHint} JD: each member sets their own in preferences.` : ''].filter(Boolean).join(' ');
        describeMessage = (filled.length ? `Filled: ${filled.join(', ')}. Check each step before you create.` : 'Nothing to fill from that sentence.') +
            (extra ? ' ' + extra : '') + (read.source === 'keywords' ? ' (simple reading, no AI)' : ' (read by AI)');
        saveChanges();
        renderPage();
    }

    // The eight cities the server knows (cities table). Trips use regions instead.
    const CITIES = ['Amman', 'Irbid', 'Ajloun', 'Jerash', 'Aqaba', 'Madaba', 'Salt', 'Wadi Musa (Petra)'];

    // "Amman · Rainbow Street", or just "Amman" when no area was typed (no stray separator).
    function placeLabel(form, short = false) {
        const area = String(form.area || '').trim();
        if (short) return area.split(',')[0].trim() || form.city || '';
        return [form.city, area].filter(Boolean).join(' · ');
    }

    function createView(step = '1') {
        if (pageState.create.type === 'other') return createEventView();
        const count = clamp(+step || 1, 1, 4),
            creationForm = pageState.create,
            backgroundColor = ['var(--but)', 'var(--lil)', 'var(--mint)', 'var(--coral-l)'][count - 1];
        if (creationForm.type === 'tourism' && !['North Jordan','Central Jordan','South Jordan','Anywhere in Jordan'].includes(creationForm.city)) { creationForm.area=creationForm.area || creationForm.city; creationForm.city='Anywhere in Jordan'; }
        let next;
        if (count < 4) {
            next = `<button class="btn l" data-act="cnext" ${count === 1 ? '' : ''}>Continue ${icon('arrow')}</button>`;
        } else {
            next = `<button class="btn c l" data-act="ccreate">${creationForm.type === 'other' ? 'Send brief & compare offers' : 'Create Gather'} ${icon('check')}</button>`;
        }
        let body = '';
        if (count === 1)
            body = `<div class="cap">New Gather · 1 of 4</div><h1 class="pfq" style="font-size:clamp(2.6rem,6vw,5.6rem);margin:16px 0 12px">What are we planning?</h1><p class="sm" style="font-size:1.1rem;max-width:44ch">Give it a name your group will recognise in a notification.</p>
    <div class="mt32" style="max-width:720px">${describeBox()}<label class="field"><span>Gather name</span><input class="in big" id="cname" autocomplete="off" required maxlength="100" placeholder="Friday Dinner Club" value="${escapeHtml(creationForm.name)}" style="color:var(--ink);border-color:var(--ink)"></label>
    <label class="field mt24"><span>A line about it <small class="mut">(optional)</small></span><input class="in" id="cnote" autocomplete="off" maxlength="240" placeholder="Somewhere we can actually hear each other" value="${escapeHtml(creationForm.note || '')}"></label>
    <div class="field mt24"><span>Pick a cover colour</span><div class="covers">${coverChoices.map(key => `<button style="background:${key}" class="${creationForm.cover === key ? 'on' : ''}" data-act="ccover" data-k="${key}" aria-label="${coverColorNames[key]}" aria-pressed="${creationForm.cover === key}"></button>`).join('')}</div></div></div>`;
        if (count === 2)
            body = `<div class="cap">New Gather · 2 of 4</div><h1 class="pfq" style="font-size:clamp(2.6rem,6vw,5.6rem);margin:16px 0 28px">What kind of plan?</h1>
    <div class="grid g4" style="gap:18px">${Object.entries(gatherTypes)
                .map(
    ([key, target], index) =>
        `<button class="tcard ${creationForm.type === key ? 'on' : ''}" data-act="ctype" data-k="${key}" aria-pressed="${creationForm.type === key}" style="--i:${index}">${photo(target.ph, { w: 700, inner: '<div class="shade"></div>' })}<span class="ck">${icon('check')}</span><div>${icon(target.ic)}<h3 class="mt8">${target.short}</h3><small style="opacity:.85">${target.blurb}</small></div></button>`
    )
            .join('')}</div>
    <p class="mt24 sm" style="max-width:56ch">You won’t pick the place here. Gather works that out after everyone submits their preferences.</p>`;
        if (count === 3)
            body = `<div class="cap">New Gather · 3 of 4</div><h1 class="pfq" style="font-size:clamp(2.6rem,6vw,5.6rem);margin:16px 0 28px">Where & when could this happen?</h1>
    <div class="grid g2" style="gap:24px;align-items:start"><div><label class="field"><span>City</span><select class="in" id="ccity" required><option value="" disabled ${creationForm.city ? '' : 'selected'}>Choose a city</option>${CITIES.map(item => `<option ${item === creationForm.city ? 'selected' : ''}>${item}</option>`).join('')}</select></label>
     <label class="field"><span>Area or neighbourhood <small class="mut">(optional)</small></span><input class="in" id="carea" autocomplete="off" maxlength="140" value="${escapeHtml(creationForm.area)}" placeholder="Rainbow Street, Jabal Amman…"></label>
     <div class="field"><span>Possible dates</span><div class="dateInputs"><label class="field"><span>From</span><input class="in" type="date" id="cfrom" min="${today}" value="${escapeHtml(creationForm.startDate)}" required></label><label class="field"><span>To</span><input class="in" type="date" id="cto" value="${escapeHtml(creationForm.endDate)}" required></label></div></div></div>
     <div class="mapbox rv z" style="height:400px">${mapSvg({
    w: 700,
    h: 520,
    pins: [
     [300, 300, '#FF6A4D'],
     [470, 210, '#3347FF']
    ],
    rad: 0,
    labels: creationForm.city === 'Amman' ? [
     ['JABAL AMMAN', 130, 90],
     ['RAINBOW ST', 360, 160],
     ['DOWNTOWN', 90, 430],
     ['ABDOUN', 440, 440]
    ] : [[String(creationForm.city || '').toUpperCase(), 260, 250]]
    })}<div class="hud" style="left:16px;top:16px">${sticker(icon('pin') + ' ' + escapeHtml(creationForm.area.split(',')[0] || creationForm.city), '', 'background:#fff;color:var(--ink)')}</div></div></div>`;
        if (count === 4) {
            const target = gatherTypes[creationForm.type];
            body = `<div class="cap">New Gather · 4 of 4</div><h1 class="pfq" style="font-size:clamp(2.6rem,6vw,5.6rem);margin:16px 0 28px">Ready to invite?</h1><div class="card" style="max-width:760px;padding:34px"><div class="grid g2" style="gap:26px">${[
                ['Gather', creationForm.name || 'Untitled Gather'],
                ['Type', target.short],
                ['Where', placeLabel(creationForm)],
                ['When', creationForm.from + ' – ' + creationForm.to]
            ]
                    .map(
                    ([key, value]) =>
                        `<div><div class="cap mut">${key}</div><b class="d" style="font-size:1.7rem;display:block;margin-top:6px;line-height:1.05">${escapeHtml(value)}</b></div>`
                )
                            .join('')}</div>
     <div class="card but mt24 row g16" style="box-shadow:none;padding:16px 20px">${icon('users')}<span class="sm b">Next: invite your group. Everyone, you included, submits their own availability and preferences.</span></div>
     <div class="row g8 mt16 sm mut">Your group’s type and preferences stay connected throughout the plan.</div></div>`;
        }
        if (creationForm.type === 'other' && count === 2) {
            body += `<div class="card mt32" style="padding:28px"><h3>Tell us about your occasion</h3>
                <label class="field mt24"><span>Planning stage</span><select class="in" id="cstage">${['Starting from scratch','Venue already chosen','Finishing touches'].map(value=>`<option ${creationForm.planningStage===value?'selected':''}>${value}</option>`).join('')}</select></label>
                <label class="field"><span>Type of occasion</span><select class="in" id="coccasion">${['Birthday','Graduation','Study session','Family gathering'].map(value=>`<option ${creationForm.occasion===value?'selected':''}>${value}</option>`).join('')}</select></label>
                <label class="field"><span>Help needed</span><select class="in" id="csupport">${['Full planning','Venue & setup','Decorations & styling','Space only'].map(value=>`<option ${creationForm.support===value?'selected':''}>${value}</option>`).join('')}</select></label></div>`;
        }
        if (creationForm.type === 'other' && count === 3) body += `<div class="card mt24"><div class="grid g2"><label class="field"><span>Total group budget (JD)</span><input class="in" id="ctotal" type="number" min="1" value="${creationForm.totalBudget ?? ''}"></label><label class="field"><span>People</span><input class="in" id="csize" type="number" min="1" max="100" value="${creationForm.groupSize ?? ''}"></label></div></div>`;
        if (creationForm.type === 'other' && count === 4) {
            body = body.replace('Ready to invite?', 'Ready for a few good offers?').replace('Next: invite your group. Everyone, you included, submits their own availability and preferences.', 'Next: three event managers receive your brief. Compare example offers, vote, then contact the winner.');
            body += `<div class="row g8 w mt24"><span class="chip but">${escapeHtml(creationForm.occasion)}</span><span class="chip mint">${escapeHtml(creationForm.planningStage)}</span><span class="chip lil">${creationForm.totalBudget} JD total · ${creationForm.groupSize} people</span></div>`;
        }
        if (creationForm.type === 'tourism' && count === 3) {
            body = body.replace('City</span>', 'Region to explore</span>');
            const start = body.indexOf('<select class="in" id="ccity"');
            const end = body.indexOf('</select>', start);
            body = body.slice(0,start) + `<select class="in" id="ccity" required>${['Anywhere in Jordan','North Jordan','Central Jordan','South Jordan'].map(value=>`<option ${creationForm.city===value?'selected':''}>${value}</option>`).join('')}` + body.slice(end);
            body = body.replace('Area or neighbourhood', 'Starting city').replace('Rainbow Street, Jabal Amman…','Amman, Irbid, Aqaba…').replaceAll('JABAL AMMAN','NORTH JORDAN').replaceAll('RAINBOW ST','CENTRAL JORDAN').replaceAll('DOWNTOWN','SOUTH JORDAN').replaceAll('ABDOUN','JORDAN');
            body += `<label class="field mt24"><span class="row g8"><input id="cguide" type="checkbox" ${creationForm.guide?'checked':''}> Add a local guide to the plan</span><small>Choose the destination together first. Contact a guide after the vote.</small></label>`;
        }
        if (count === 2) body = window.GatherProviderUI.preferenceTabs({ type: creationForm.type, name: creationForm.name }, {}, body, 'Gather type');
        return `<div class="cflow"><div class="cmain" style="background:${backgroundColor}">
    <div class="steprail">${creationSteps.map((value, index) => `<span aria-current="${index + 1 === count ? 'step' : 'false'}" class="${index + 1 === count ? 'on' : index + 1 < count ? 'done' : ''}"><b>${index + 1 < count ? icon('check') : index + 1}</b>${value}</span>`).join('')}</div>
    <div class="cbody">${body}<p class="createError" id="createError" role="alert"></p></div>
    <div class="row sp mt48"><button class="btn w" data-act="cback">${count === 1 ? 'Cancel' : 'Back'}</button>${next}</div></div>
   <div class="cside" style="background:var(--fog)"><div class="pxc">${createTicket()}</div><p class="sm mut mt24" style="padding:0 6px">Your ticket updates as you go. Friends see this when they get invited.</p>
     <div class="row g8 mt16" style="padding:0 6px">${renderAvatarStack([people.me], 'sm')}<span class="sm mut">You’re the room manager</span></div></div></div>`;
    }
    function configurePageHelpers() {
/* ================= GATHER — core ================= */
        queryElement = (selector, rootElement = document) => rootElement.querySelector(selector);
        queryElements = (selector, rootElement = document) => [...rootElement.querySelectorAll(selector)];

        escapeHtml = text =>
            String(text ?? '').replace(
                /[&<>"]/g,
                color => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' })[color]
            );

        initials = fullName =>
            fullName
                .split(' ')
                .map(width => width[0])
                .join('')
                .slice(0, 2)
                .toUpperCase();

        clamp = (value, minimum, maximum) => Math.max(minimum, Math.min(maximum, value));

        getPageContent = () => queryElement('#app');
    }

    function configureIconPaths() {

            /* ---------- icons ---------- */
        iconPaths = {
            cal: '<rect x="3" y="4.5" width="18" height="16" rx="3"/><path d="M8 2.5v4M16 2.5v4M3 10h18"/>',
            wallet: '<path d="M3 7.5A2.5 2.5 0 0 1 5.5 5H19a2 2 0 0 1 2 2v2"/><path d="M3 7.5V17a2.5 2.5 0 0 0 2.5 2.5H19a2 2 0 0 0 2-2V10a1 1 0 0 0-1-1H5.5A2.5 2.5 0 0 1 3 6.5"/><circle cx="16.5" cy="14" r="1.2"/>',
            spark: '<path d="M12 3l2.1 5.9L20 11l-5.9 2.1L12 19l-2.1-5.9L4 11l5.9-2.1z"/>',
            check: '<path d="M5 12.5l4.5 4.5L19 7.5"/>',
            x: '<path d="M6 6l12 12M18 6L6 18"/>',
            pin: '<path d="M12 21s7-6.2 7-11.5a7 7 0 1 0-14 0C5 14.8 12 21 12 21z"/><circle cx="12" cy="9.5" r="2.5"/>',
            clock: '<circle cx="12" cy="12" r="9"/><path d="M12 7v5l3.5 2"/>',
            users: '<circle cx="9" cy="8" r="3.5"/><path d="M2.5 20c.6-3.6 3.2-5.5 6.5-5.5s5.9 1.9 6.5 5.5"/><path d="M16 4.7a3.5 3.5 0 0 1 0 6.6M18 14.8c2 .6 3.2 2.3 3.5 5.2"/>',
            vote: '<path d="M4 12l3-8h10l3 8v7a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1z"/><path d="M4 12h5l1 2h4l1-2h5"/><path d="M9 8.5l2 2 4-4"/>',
            camera: '<path d="M4 8h3l1.5-2.5h7L17 8h3a1 1 0 0 1 1 1v9a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V9a1 1 0 0 1 1-1z"/><circle cx="12" cy="13" r="3.8"/>',
            video: '<rect x="2.5" y="6" width="13" height="12" rx="3"/><path d="M15.5 10.5l6-3.5v10l-6-3.5"/>',
            link: '<path d="M10 14a4.5 4.5 0 0 0 6.4 0l3-3a4.5 4.5 0 0 0-6.4-6.4l-1 1"/><path d="M14 10a4.5 4.5 0 0 0-6.4 0l-3 3a4.5 4.5 0 0 0 6.4 6.4l1-1"/>',
            bell: '<path d="M6 16.5V11a6 6 0 1 1 12 0v5.5l1.5 2h-15z"/><path d="M10 21h4"/>',
            heart: '<path d="M12 20s-8-4.8-8-10.5A4.5 4.5 0 0 1 12 7a4.5 4.5 0 0 1 8 2.5C20 15.2 12 20 12 20z"/>',
            search: '<circle cx="11" cy="11" r="6.5"/><path d="M16 16l4.5 4.5"/>',
            plus: '<path d="M12 5v14M5 12h14"/>',
            arrow: '<path d="M5 12h14M13 6l6 6-6 6"/>',
            back: '<path d="M19 12H5M11 6l-6 6 6 6"/>',
            star: '<path d="M12 3.5l2.6 5.4 5.9.8-4.3 4.1 1 5.9L12 17l-5.2 2.7 1-5.9L3.5 9.7l5.9-.8z"/>',
            lock: '<rect x="4.5" y="10.5" width="15" height="10" rx="3"/><path d="M8 10.5V8a4 4 0 0 1 8 0v2.5"/>',
            gift: '<rect x="3.5" y="9" width="17" height="11" rx="2"/><path d="M12 9v11M3.5 13h17M12 9c-3 0-5-1-5-3a2 2 0 0 1 3.5-1.3C11.5 6 12 9 12 9zM12 9c3 0 5-1 5-3a2 2 0 0 0-3.5-1.3C12.5 6 12 9 12 9z"/>',
            map: '<path d="M9 4L3 6.5v13.5l6-2.5 6 2.5 6-2.5V4l-6 2.5z"/><path d="M9 4v13.5M15 6.5V20"/>',
            compass: '<circle cx="12" cy="12" r="9"/><path d="M15.5 8.5l-2 5-5 2 2-5z"/>',
            home: '<path d="M3.5 11L12 4l8.5 7"/><path d="M5.5 9.5V20h13V9.5"/>',
            food: '<path d="M7 3v8M4.5 3v5a2.5 2.5 0 0 0 5 0V3M7 11v10M17 21V3c-2.5 1-4 4-4 8h4"/>',
            run: '<circle cx="14.5" cy="5" r="2"/><path d="M7 21l3.5-7 3 2.5L15 21M8 11l3-3 3.5 1.5 2.5 4M10.5 14l-1-3.5"/>',
            bank: '<path d="M3 10l9-6 9 6M5 10v9M9.5 10v9M14.5 10v9M19 10v9M3 20h18"/>',
            user: '<circle cx="12" cy="8" r="4"/><path d="M4 21c.7-4 3.8-6 8-6s7.3 2 8 6"/>',
            gear: '<circle cx="12" cy="12" r="3"/><path d="M12 2.5v3M12 18.5v3M2.5 12h3M18.5 12h3M5.3 5.3l2.1 2.1M16.6 16.6l2.1 2.1M18.7 5.3l-2.1 2.1M7.4 16.6l-2.1 2.1"/>',
            flag: '<path d="M5 21V4M5 4h11l-2 4 2 4H5"/>',
            chart: '<path d="M4 20V10M10 20V4M16 20v-8M22 20H2"/>',
            grid: '<rect x="3.5" y="3.5" width="7" height="7" rx="2"/><rect x="13.5" y="3.5" width="7" height="7" rx="2"/><rect x="3.5" y="13.5" width="7" height="7" rx="2"/><rect x="13.5" y="13.5" width="7" height="7" rx="2"/>',
            upload: '<path d="M12 16V4M7 9l5-5 5 5M4 16v3a1 1 0 0 0 1 1h14a1 1 0 0 0 1-1v-3"/>',
            trash: '<path d="M4 7h16M9 7V4h6v3M6 7l1 13h10l1-13"/>',
            eye: '<path d="M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7S2 12 2 12z"/><circle cx="12" cy="12" r="3"/>',
            copy: '<rect x="8.5" y="8.5" width="12" height="12" rx="3"/><path d="M15.5 8.5V6a2 2 0 0 0-2-2H6a2 2 0 0 0-2 2v7.5a2 2 0 0 0 2 2h2.5"/>',
            tag: '<path d="M3 12.5V4h8.5L21 13.5 13.5 21z"/><circle cx="7.5" cy="8.5" r="1.3"/>',
            mic: '<rect x="9" y="3" width="6" height="11" rx="3"/><path d="M5.5 11a6.5 6.5 0 0 0 13 0M12 17.5V21"/>',
            mail: '<rect x="3" y="5" width="18" height="14" rx="3"/><path d="M3.5 7l8.5 6 8.5-6"/>',
            ext: '<path d="M14 4h6v6M20 4l-9 9M18 14v5a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V7a1 1 0 0 1 1-1h5"/>',
            mountain: '<path d="M2.5 20L9 8l4 7 2.5-4 6 9z"/>',
            sun: '<circle cx="12" cy="12" r="4"/><path d="M12 2.5v2.5M12 19v2.5M2.5 12H5M19 12h2.5M5.3 5.3l1.8 1.8M16.9 16.9l1.8 1.8M18.7 5.3l-1.8 1.8M7.1 16.9l-1.8 1.8"/>',
            moon: '<path d="M20 14.5A8.5 8.5 0 0 1 9.5 4 8.5 8.5 0 1 0 20 14.5z"/>',
            ticket: '<path d="M3 8a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2v2a2 2 0 0 0 0 4v2a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-2a2 2 0 0 0 0-4z"/><path d="M14 6v12" stroke-dasharray="2 3"/>',
            shield: '<path d="M12 3l8 3v6c0 5-3.5 8-8 9-4.5-1-8-4-8-9V6z"/>',
            dots: '<circle cx="5" cy="12" r="1.3"/><circle cx="12" cy="12" r="1.3"/><circle cx="19" cy="12" r="1.3"/>',
            shuffle:
                '<path d="M3 7h3c4 0 5 10 9 10h6M3 17h3c1.4 0 2.4-1.4 3.2-3M15 7h6M18 4l3 3-3 3M18 14l3 3-3 3"/>'
        };

        icon = (iconName, className = '') =>
            `<svg class="ic ${className}" viewBox="0 0 24 24" aria-hidden="true">${iconPaths[iconName] || ''}</svg>`;
    }

    function configurePhotoCatalog() {

            /* ---------- photography ---------- */
            /* [unsplash id, scene, g1, g2] — hotlinked; every photo has a drawn fallback so nothing ever looks broken */
        photoCatalog = projectData.photos;

        fallbackArtwork = {
            sunset: '<circle cx="270" cy="150" r="46" fill="#fff" opacity=".85"/><path d="M0 190c60-30 110-14 170-4s150-34 230-8v122H0z" fill="#000" opacity=".16"/><path d="M0 230c80-26 140-8 210-2s130-20 190-6v78H0z" fill="#000" opacity=".26"/><g fill="#000" opacity=".3"><rect x="60" y="214" width="14" height="22"/><rect x="80" y="206" width="12" height="30"/><rect x="250" y="220" width="16" height="20"/></g>',
            hills: '<circle cx="310" cy="70" r="30" fill="#fff" opacity=".6"/><path d="M-10 240L100 90l70 100 60-70 190 140z" fill="#fff" opacity=".28"/><path d="M-10 270L70 160l60 70 70-90 120 140z" fill="#000" opacity=".2"/><path d="M60 280c60-30 40-60 100-80" stroke="#fff" stroke-width="5" fill="none" stroke-dasharray="8 10" opacity=".7"/><circle cx="162" cy="198" r="7" fill="#fff"/>',
            forest: '<g fill="#000" opacity=".22"><path d="M40 300l30-130 30 130zM110 300l34-160 34 160zM190 300l28-120 28 120zM260 300l36-170 36 170z"/></g><g fill="#fff" opacity=".22"><path d="M10 300l26-100 26 100zM330 300l24-90 24 90z"/></g><circle cx="330" cy="60" r="26" fill="#fff" opacity=".55"/>',
            desert: '<circle cx="90" cy="90" r="34" fill="#fff" opacity=".7"/><path d="M-10 250c80-70 150-30 220-10s140-40 200-10v80H-10z" fill="#000" opacity=".18"/><path d="M-10 290c90-40 160-10 240 0s120-20 180 0v30H-10z" fill="#000" opacity=".3"/><path d="M230 250v-70c0-30 50-30 50 0v70z" fill="#000" opacity=".25"/>',
            night: '<g fill="#fff"><circle cx="60" cy="50" r="2"/><circle cx="140" cy="90" r="3"/><circle cx="250" cy="40" r="2"/><circle cx="330" cy="100" r="2.5"/><circle cx="200" cy="60" r="1.5"/><circle cx="90" cy="130" r="1.5"/></g><circle cx="300" cy="60" r="22" fill="#fff" opacity=".85"/><path d="M-10 260c90-50 190-20 260-10s110-20 160 0v60H-10z" fill="#000" opacity=".4"/><path d="M120 250l16-34 16 34z" fill="#ffb347"/>',
            ruins: '<g fill="#fff" opacity=".42"><rect x="50" y="110" width="26" height="150"/><rect x="110" y="110" width="26" height="150"/><rect x="170" y="110" width="26" height="150"/><rect x="230" y="110" width="26" height="150"/><rect x="290" y="110" width="26" height="150"/></g><g fill="#fff" opacity=".6"><rect x="40" y="96" width="46" height="14" rx="3"/><rect x="100" y="96" width="46" height="14" rx="3"/><rect x="160" y="96" width="46" height="14" rx="3"/><rect x="220" y="96" width="46" height="14" rx="3"/><rect x="280" y="96" width="46" height="14" rx="3"/></g><rect x="0" y="260" width="400" height="40" fill="#000" opacity=".22"/>',
            city: '<g fill="#000" opacity=".22"><rect x="20" y="150" width="46" height="150"/><rect x="74" y="110" width="40" height="190"/><rect x="122" y="170" width="52" height="130"/><rect x="182" y="90" width="38" height="210"/><rect x="228" y="140" width="56" height="160"/><rect x="292" y="120" width="44" height="180"/><rect x="344" y="180" width="50" height="120"/></g><g fill="#fff" opacity=".5"><rect x="30" y="170" width="8" height="8"/><rect x="48" y="196" width="8" height="8"/><rect x="84" y="140" width="8" height="8"/><rect x="190" y="120" width="8" height="8"/><rect x="238" y="170" width="8" height="8"/><rect x="302" y="150" width="8" height="8"/></g><circle cx="320" cy="60" r="24" fill="#fff" opacity=".6"/>',
            table: '<circle cx="140" cy="150" r="82" fill="#fff" opacity=".55"/><circle cx="140" cy="150" r="58" fill="#000" opacity=".12"/><circle cx="118" cy="140" r="14" fill="#fff" opacity=".6"/><circle cx="160" cy="162" r="18" fill="#fff" opacity=".45"/><circle cx="290" cy="100" r="46" fill="#fff" opacity=".5"/><circle cx="290" cy="100" r="28" fill="#000" opacity=".13"/><circle cx="300" cy="230" r="38" fill="#fff" opacity=".4"/><rect x="236" y="196" width="10" height="80" rx="5" fill="#fff" opacity=".6" transform="rotate(20 241 236)"/>',
            cafe: '<ellipse cx="140" cy="200" rx="70" ry="14" fill="#000" opacity=".15"/><path d="M80 130h120v50a60 60 0 0 1-120 0z" fill="#fff" opacity=".75"/><path d="M200 146h22a18 18 0 0 1 0 36h-26" stroke="#fff" stroke-width="10" fill="none" opacity=".7"/><path d="M110 108c-10-18 10-24 0-42M150 108c-10-18 10-24 0-42M180 108c-10-18 10-24 0-42" stroke="#fff" stroke-width="5" fill="none" opacity=".6" stroke-linecap="round"/><circle cx="310" cy="210" r="46" fill="#fff" opacity=".35"/>',
            bowl: '<g fill="#fff" opacity=".8"><rect x="230" y="70" width="26" height="70" rx="13"/><rect x="270" y="90" width="26" height="70" rx="13"/><rect x="310" y="70" width="26" height="70" rx="13"/><rect x="250" y="120" width="26" height="70" rx="13"/><rect x="290" y="120" width="26" height="70" rx="13"/></g><circle cx="120" cy="190" r="56" fill="#000" opacity=".4"/><g fill="#fff" opacity=".6"><circle cx="106" cy="170" r="6"/><circle cx="126" cy="166" r="6"/><circle cx="116" cy="184" r="6"/></g><path d="M0 260h400" stroke="#fff" stroke-width="6" opacity=".4"/>',
            games: '<rect x="60" y="90" width="96" height="96" rx="20" fill="#fff" opacity=".85" transform="rotate(-12 108 138)"/><g fill="#000" opacity=".5" transform="rotate(-12 108 138)"><circle cx="86" cy="116" r="8"/><circle cx="130" cy="116" r="8"/><circle cx="108" cy="138" r="8"/><circle cx="86" cy="160" r="8"/><circle cx="130" cy="160" r="8"/></g><rect x="210" y="130" width="96" height="96" rx="20" fill="#fff" opacity=".7" transform="rotate(14 258 178)"/><g fill="#000" opacity=".45" transform="rotate(14 258 178)"><circle cx="236" cy="156" r="8"/><circle cx="280" cy="200" r="8"/></g><circle cx="320" cy="60" r="22" fill="#fff" opacity=".5"/>',
            water: '<circle cx="300" cy="70" r="32" fill="#fff" opacity=".7"/><path d="M-10 170c30-20 60-20 90 0s60 20 90 0 60-20 90 0 60 20 90 0 40-20 50-12v160H-10z" fill="#fff" opacity=".3"/><path d="M-10 220c30-20 60-20 90 0s60 20 90 0 60-20 90 0 60 20 90 0 40-20 50-12v100H-10z" fill="#000" opacity=".16"/><ellipse cx="150" cy="190" rx="44" ry="10" fill="#fff" opacity=".5"/>',
            museum: '<rect x="40" y="50" width="120" height="150" fill="#fff" opacity=".7" rx="4"/><rect x="52" y="62" width="96" height="126" fill="#000" opacity=".2"/><circle cx="100" cy="110" r="26" fill="#fff" opacity=".5"/><rect x="200" y="70" width="150" height="100" fill="#fff" opacity=".6" rx="4"/><rect x="212" y="82" width="126" height="76" fill="#000" opacity=".18"/><rect x="0" y="250" width="400" height="50" fill="#000" opacity=".2"/>',
            friends:
                '<g fill="#fff" opacity=".7"><circle cx="110" cy="120" r="30"/><circle cx="200" cy="100" r="34"/><circle cx="292" cy="124" r="30"/></g><g fill="#000" opacity=".22"><path d="M50 280c0-60 30-86 60-86s60 26 60 86zM140 280c0-66 30-94 60-94s60 28 60 94zM232 280c0-60 30-86 60-86s60 26 60 86z"/></g>',
            market: '<path d="M0 50h400" stroke="#fff" stroke-width="3" opacity=".6"/><g fill="#fff" opacity=".85"><ellipse cx="60" cy="100" rx="22" ry="28"/><ellipse cx="150" cy="120" rx="26" ry="32"/><ellipse cx="250" cy="96" rx="22" ry="28"/><ellipse cx="340" cy="124" rx="24" ry="30"/></g><g stroke="#fff" stroke-width="2" opacity=".6"><path d="M60 50v22M150 50v38M250 50v22M340 50v44"/></g><rect x="0" y="230" width="400" height="70" fill="#000" opacity=".22"/>',
            picnic: '<rect x="40" y="130" width="320" height="140" fill="#fff" opacity=".45" transform="skewX(-12)"/><g fill="#000" opacity=".12" transform="skewX(-12)"><rect x="40" y="130" width="40" height="140"/><rect x="120" y="130" width="40" height="140"/><rect x="200" y="130" width="40" height="140"/><rect x="280" y="130" width="40" height="140"/></g><circle cx="150" cy="190" r="26" fill="#fff" opacity=".8"/><circle cx="240" cy="210" r="20" fill="#fff" opacity=".7"/><circle cx="320" cy="70" r="28" fill="#fff" opacity=".55"/>',
            castle: '<g fill="#000" opacity=".28"><rect x="110" y="110" width="40" height="120"/><rect x="170" y="80" width="50" height="150"/><rect x="240" y="120" width="40" height="110"/><rect x="100" y="100" width="60" height="12"/><rect x="160" y="70" width="70" height="12"/><rect x="230" y="110" width="60" height="12"/></g><g fill="#000" opacity=".22"><path d="M0 300l40-100 40 100zM300 300l36-110 36 110z"/></g><circle cx="50" cy="60" r="26" fill="#fff" opacity=".6"/>'
        };

        unsplashUrl = (id, width) =>
            `https://images.unsplash.com/photo-${id}?auto=format&fit=crop&w=${width}&q=70`;

        person = id => people[id] || { id, name: id, c: 0 };

        renderAvatar = (member, className = '', extra = '') =>
            `<span class="av c${member.c} ${className}" title="${escapeHtml(member.name)}" ${extra}>${member.id === 'me' && typeof pageState !== 'undefined' && pageState.me && pageState.me.avatar ? `<img src="${escapeHtml(pageState.me.avatar)}" alt="">` : initials(member.name)}</span>`;

        renderAvatarStack = (list, className = '', maximumVisible = 6) =>
            `<span class="stack ${className}">${list
                .slice(0, maximumVisible)
                .map((member, index) => renderAvatar(member, '', `style="--i:${index}"`))
                .join(
                    ''
                )}${list.length > maximumVisible ? `<span class="av sm c2" style="margin-left:-9px">+${list.length - maximumVisible}</span>` : ''}</span>`;

        createMemberRecord = (person2, options = {}) => ({
            id: person2.id,
            name: person2.name,
            c: person2.c,
            prefs: false,
            voted: false,
            joined: true,
                ...options
        });

        sticker = (text, className = '', style = '') =>
            `<span class="sticker ${className}" style="${style}">${text}</span>`;

        updateTicket = () => {
            pageState.create.from = formatDate(pageState.create.startDate);
            pageState.create.to = formatDate(pageState.create.endDate);
            const ticket = document.querySelector('#tkt');
            if (ticket) ticket.outerHTML = createTicket();
        };
    }

    async function configurePageRendering() {

        renderPage = () => {
            pageState.create.from = formatDate(pageState.create.startDate);
            pageState.create.to = formatDate(pageState.create.endDate);
            content.innerHTML = createView(step);
            content.querySelectorAll('.rv').forEach(button => button.classList.add('vis'));
            content.querySelector('.cbody h1')?.setAttribute('tabindex', '-1');
            if (step === 3 && pageState.create.type !== 'other') {
                const from = content.querySelector('#cfrom'),
                    to = content.querySelector('#cto');
                to.min = from.value;
                const hud = content.querySelector('.hud');
                if (hud) hud.title = 'Illustrative area preview';
            }
        };

        step = readStep();

        if (step > 1 && !pageState.create.name.trim()) step = 1;

        renderPage();

        await loadNavbar();
    }

    const keys = {
        cname: 'name',
        cnote: 'note',
        ccity: 'city',
        carea: 'area',
        cfrom: 'startDate',
        cto: 'endDate', cstage:'planningStage', coccasion:'occasion', csupport:'support', ctotal:'totalBudget', csize:'groupSize', cguide:'guide'
    };
    content.addEventListener('input', event => {
        const key = keys[event.target.id];
        if (!key) return;
        pageState.create[key] = event.target.type === 'checkbox' ? event.target.checked : ['totalBudget','groupSize'].includes(key) ? Number(event.target.value) : event.target.value;
        if (key === 'endDate') pageState.create.customEndDate = Boolean(event.target.value);
        if (key === 'startDate') {
            const to = document.querySelector('#cto');
            if (to) {
                to.min = event.target.value;
                if (!pageState.create.customEndDate || pageState.create.endDate < event.target.value) {
                    pageState.create.endDate = suggestedEndDate(event.target.value);
                    pageState.create.customEndDate = false;
                    to.value = pageState.create.endDate;
                }
            }
        }
        saveChanges();
        updateTicket?.();
        error('');
    });
    content.addEventListener('click', async event => {
        if (event.target.closest('[data-retry]')) return initializePage();
        const button = event.target.closest('[data-act]');
        if (!button || busy) return;
        const action = button.dataset.act;
        if (action === 'cdescribe') return describePlan(button);
        if (action === 'eventtype') {
            pageState.create.occasion = button.dataset.value;
            saveChanges(); renderPage();
        }
        if (['eventnext', 'eventback', 'eventedit'].includes(action)) {
            if (action === 'eventnext' && (eventStep === 1 ? !valid(1) : !valid(3))) return;
            if (action === 'eventback' && eventStep === 1) return window.GatherMotion.navigate('create.html?type=restaurant#step-2');
            busy = true;
            try {
                await window.GatherMotion.transition(() => {
                    eventStep = action === 'eventedit' ? 1 : eventStep + (action === 'eventnext' ? 1 : -1);
                    saveChanges(); renderPage();
                    window.scrollTo({top: 0, behavior: 'instant'});
                    content.querySelector('h1')?.setAttribute('tabindex', '-1');
                    content.querySelector('h1')?.focus({preventScroll: true});
                });
            } finally {
                busy = false;
            }
        }
        if (action === 'ccover') {
            pageState.create.cover = button.dataset.k;
            saveChanges();
            renderPage();
        }
        if (action === 'ctype') {
            // This choice opens the event flow immediately, so cover the layout change.
            if (button.dataset.k === 'other') {
                busy = true;
                try {
                    await window.GatherMotion.transition(() => {
                        pageState.create.type = 'other';
                        // Events choose their own city on step 2; a trip region is not a city.
                        if (!CITIES.includes(pageState.create.city)) pageState.create.city = '';
                        pageState.create.area = '';
                        eventStep = 1;
                        saveChanges();
                        renderPage();
                        window.scrollTo({top: 0, behavior: 'instant'});
                        const heading = content.querySelector('h1');
                        heading?.setAttribute('tabindex', '-1');
                        heading?.focus({preventScroll: true});
                    });
                } finally {
                    busy = false;
                }
                return;
            }
            pageState.create.type = button.dataset.k;
            if (button.dataset.k !== 'tourism' && pageState.create.city.includes('Jordan')) { pageState.create.city=''; pageState.create.area=''; }
            saveChanges();
            renderPage();
        }
        if (action === 'cnext' && valid(step)) goStep(Math.min(4, step + 1));
        if (action === 'cback') {
            if (step === 1) window.GatherMotion.navigate('../dashboard/dashboard.html');
            else goStep(step - 1);
        }
        if (action === 'ccreate') {
            if (!valid(1) || !valid(3)) return;
            busy = true;
            button.disabled = true;
            try {
                // The server (RoomsController.Create) checks everything again, saves the room and
                // redirects to Invite. The draft stays until Invite has loaded the real room.
                const form = createRoomForm(pageState.create);
                window.GatherMotion.confetti(70);
                window.GatherMotion.submit(form);
            } catch (event2) {
                error('Your Gather could not be created. Please try again.');
                console.error(event2);
                busy = false;
                button.disabled = false;
            }
        }
    });
    // Coming back with the browser's Back button after creating: make the form usable again.
    window.addEventListener('pageshow', event => {
        if (!event.persisted || !renderPage) return;
        busy = false;
        renderPage();
    });
    window.addEventListener('hashchange', () => {
        if (!renderPage) return;
        const next = readStep();
        if (next > step && !valid(step)) return;
        step = next;
        renderPage();
    });
    initializePage();
})();
