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
            next = `<button class="btn c l" data-act="ccreate">Create Gather ${icon('check')}</button>`;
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
        iconPaths = window.GatherArt.iconPaths;

        icon = (iconName, className = '') =>
            `<svg class="ic ${className}" viewBox="0 0 24 24" aria-hidden="true">${iconPaths[iconName] || ''}</svg>`;
    }

    function configurePhotoCatalog() {

            /* ---------- photography ---------- */
            /* [unsplash id, scene, g1, g2] — hotlinked; every photo has a drawn fallback so nothing ever looks broken */
        photoCatalog = projectData.photos;

        fallbackArtwork = window.GatherArt.fallbackArtwork;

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
