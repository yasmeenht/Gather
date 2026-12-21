/* Six preference steps from GatherFinal. Drafts and answers are scoped to room + member. */
(() => {
    'use strict';
    const scriptURL = document.currentScript.src;
    const params = new URLSearchParams(location.search);
    const requestedId = params.get('room') || params.get('id');
    let projectData,
        people,
        gatherTypes,
        rooms,
        currentRoom,
        memberId,
        step = Math.max(1, Math.min(6, +params.get('step') || 1));
    let renderPage, saveDraft, calendar;
    let cleanupCallbacks = [];
    const pageState = { me: {} };
    const actionHandlers = {},
        pageInitializers = {};
    const currentRoute = { args: [] };
    const content = document.querySelector('#app');
    const registerCleanup = (callback) => cleanupCallbacks.push(callback);
    // Rooms come from /api/rooms; questions and my own answers from /api/rooms/{id}/preferences.
    const repository = {
        async load() {
            const data = await this.getJSON('/api/rooms');
            if (!Array.isArray(data.rooms) || !data.people || !data.types) throw Error('Invalid rooms data');
            return data;
        },
        preferences(id) {
            return this.getJSON('/api/rooms/' + encodeURIComponent(id) + '/preferences');
        },
        // Saves only the signed-in member's answers (draft, or submitted when payload.submit).
        save(id, payload) {
            return gatherPut('/api/rooms/' + encodeURIComponent(id) + '/preferences', payload);
        },
        async getJSON(url) {
            // X-Requested-With makes the server answer 401 instead of redirecting to the login HTML.
            const response = await fetch(url, {
                headers: { Accept: 'application/json', 'X-Requested-With': 'XMLHttpRequest' }
            });
            if (response.status === 401) {
                location.assign('/pages/login/login.html?returnUrl=' + encodeURIComponent(location.pathname + location.search));
                return new Promise(() => {});
            }
            if (!response.ok) throw Error('Request failed (' + response.status + ')');
            return response.json();
        }
    };
    let serverPreferences = null,
        optionIds = {},
        lastSavedDraft = '';
    const TRIP_REGIONS = { 'North Jordan': 'north', 'Central Jordan': 'central', 'South Jordan': 'south' };
    window.GatherPreferencesRepository = repository;
    let returnFocus;
    function closeModal() {
        document.querySelector('.scrim')?.remove();
        document.body.style.overflow = '';
        returnFocus?.focus();
    }
    document.addEventListener('keydown', (event) => {
        const dialog = document.querySelector('.modal');
        if (!dialog) return;
        if (event.key === 'Escape') closeModal();
        if (event.key === 'Tab') {
            const items = [...dialog.querySelectorAll('button,a[href],input')];
            const first = items[0],
                last = items.at(-1);
            if (event.shiftKey && document.activeElement === first) {
                event.preventDefault();
                last?.focus();
            } else if (!event.shiftKey && document.activeElement === last) {
                event.preventDefault();
                first?.focus();
            }
        }
    });
    async function initializePage() {
        try {
            projectData = await repository.load();
            rooms = projectData.rooms;
            people = projectData.people;
            gatherTypes = projectData.types;
            currentRoom = requestedId ? rooms.find((room) => room.id === requestedId) : rooms[0];
            if (!currentRoom) throw Error('Gather not found');
            memberId = projectData.currentUserId || 'me';
            me = currentRoom.members.find((member) => member.id === memberId);
            if (!me || !me.joined) {
                content.innerHTML =
                    '<div class="page wrap"><h2>Join the Gather first</h2><p class="mt16 mut">Only joined members can submit preferences.</p><a class="btn mt24" href="../room/room.html?room=' +
                    encodeURIComponent(currentRoom.id) +
                    '">Back to room</a></div>';
                return;
            }
            serverPreferences = await repository.preferences(currentRoom.id);

            roomStart = currentRoom.startDate;
            roomEnd = currentRoom.endDate;
            setCalendarMonth(new Date(roomStart + 'T12:00:00'));

            configurePageHelpers();
            configureIconPaths();
            configurePhotoCatalog();
            applyServerOptions();
            configureShell();
            configure1Availability();
            configure2Budget();
            configure3WhatDoYouWant();
            configure4Location();
            configure6Review();
            configureBrowserPersistence();
            configurePageRendering();
        } catch (error) {
            console.error(error);
            content.innerHTML =
                '<div class="page wrap"><h2>Preferences</h2><p class="mt16" role="alert">We couldn’t load your preferences.</p><a class="btn mt24" href="../rooms/rooms.html">Back to rooms</a></div>';
        }
    }
    /* ---------- answers from and to the server ---------- */

    // PCFG keeps the icons and photos; the server decides which questions and answers exist.
    function applyServerOptions() {
        const settings = PCFG[currentRoom.type] || PCFG.other;
        const options = serverPreferences?.options || {};
        optionIds = {};
        settings.groups = settings.groups
            .filter((group) => options[group.g]?.length)
            .map((group) => {
                const fromServer = options[group.g];
                const known = new Map(group.o.map((option) => [option[0], option]));
                optionIds[group.g] = Object.fromEntries(fromServer.map((option) => [option.label, option.id]));
                return {
                    ...group,
                    multi: fromServer[0].allowsMany ? 1 : 0,
                    o: fromServer.map((option) => known.get(option.label) || [option.label, group.o[0]?.[1]])
                };
            });
    }

    // My saved answers (from the server) replace the page's starting values.
    function applySavedAnswers() {
        const mine = serverPreferences?.mine;
        if (!mine) return;
        const preference = getCurrentPreferences();
        preference.av = readAvailability(mine.av);
        preference.budget = Number(mine.budget);
        for (const group of (PCFG[currentRoom.type] || PCFG.other).groups) preference.sel[group.g] = [...(mine.sel[group.g] || [])];
        if (mine.area) preference.area = mine.area;
        if (mine.radius) preference.radius = mine.radius;
        preference.text = mine.text || '';
        preference.cons = [...(mine.cons || [])];
        preference.guide = mine.guide;
        preference.wish = mine.wish || '';
    }

    // The page's values in PreferencesViewModel's shape: days of the room's month → dates, labels → option ids.
    function preferencesPayload(submit) {
        const preference = getCurrentPreferences();
        const trip = currentRoom.type === 'tourism';
        return {
            budget: Number(preference.budget),
            submit,
            slots: Object.entries(preference.av)
                .map(([date, hours]) => ({ date, fromHour: hours[0], toHour: hours[1] }))
                .sort((a, b) => a.date.localeCompare(b.date)),
            optionIds: (PCFG[currentRoom.type] || PCFG.other).groups
                .flatMap((group) => (preference.sel[group.g] || []).map((label) => optionIds[group.g]?.[label]))
                .filter(Boolean),
            area: preference.area || null,
            region: trip ? TRIP_REGIONS[preference.area] || null : null,
            maxDistance: preference.radius || null,
            distanceUnit: trip ? 'minutes' : 'km',
            wantsGuide: Boolean(preference.guide),
            wishes: (preference.wish || '').trim() || null
        };
    }

    // The server draft is the real draft. Changes not sent yet wait in sessionStorage (this tab only)
    // under a key with the room id, so a reload before the next step change keeps them.
    const unsentKey = () => 'gather.prefs.unsent.' + currentRoom.id;
    function bufferUnsent() {
        if (isLocked()) return;
        try {
            if (JSON.stringify(preferencesPayload(false)) === lastSavedDraft) sessionStorage.removeItem(unsentKey());
            else sessionStorage.setItem(unsentKey(), JSON.stringify(getCurrentPreferences()));
        } catch { /* storage full or blocked: the next step change still saves to the server */ }
    }
    function clearUnsent() {
        try { sessionStorage.removeItem(unsentKey()); } catch { /* nothing to clear */ }
    }
    function restoreUnsent() {
        // Submitted answers are final: never mix in old unsent edits from this tab.
        if (isLocked()) return clearUnsent();
        let saved = null;
        try { saved = JSON.parse(sessionStorage.getItem(unsentKey())); } catch { saved = null; }
        if (!saved || typeof saved !== 'object') return;
        const preference = getCurrentPreferences();
        if (saved.av) preference.av = readAvailability(saved.av);
        for (const key of ['budget', 'area', 'radius', 'text', 'guide', 'wish']) if (key in saved) preference[key] = saved[key];
        if (Array.isArray(saved.cons)) preference.cons = [...saved.cons];
        if (saved.sel && typeof saved.sel === 'object') Object.assign(preference.sel, saved.sel);
    }

    // Moving between steps saves a draft, only when something changed since the last save.
    async function saveServerDraft() {
        if (isLocked()) return true;
        const payload = preferencesPayload(false);
        const key = JSON.stringify(payload);
        if (key === lastSavedDraft) { clearUnsent(); return true; }
        try {
            await repository.save(currentRoom.id, payload);
            lastSavedDraft = key;
            bufferUnsent();
            return true;
        } catch (error) {
            showToast(error.message || 'Your draft could not be saved.');
            if (error.status === 409 || error.status === 400) await reloadSavedAnswers();
            return false;
        }
    }

    // D9: drafts can change until I submit. After that, or once the room has moved past preferences, answers are read-only.
    function isLocked() {
        return Boolean(submitted) || !['setup', 'prefs'].includes(currentRoom.stage);
    }

    // After a 409 (already submitted, maybe in another tab) or 400 (preferences closed): show what the server really has.
    async function reloadSavedAnswers() {
        try {
            const fresh = (await repository.load()).rooms.find((room) => room.id === currentRoom.id);
            if (fresh) Object.assign(currentRoom, fresh);
            serverPreferences = await repository.preferences(currentRoom.id);
            submitted = Boolean(serverPreferences?.mine?.submitted);
            applySavedAnswers();
            lastSavedDraft = serverPreferences?.mine ? JSON.stringify(preferencesPayload(false)) : '';
            clearUnsent();
        } catch (error) {
            console.error(error);
        }
        renderPage();
    }

    // The read-only page: my saved answers, nothing to edit.
    function lockedView() {
        const preference = getCurrentPreferences();
        const roomUrl = '../room/room.html?room=' + encodeURIComponent(currentRoom.id);
        const days = Object.keys(preference.av || {}).sort()
            .map((day) => dateLabel(day, 'long') + ' · ' + preference.av[day][0] + ':00–' + preference.av[day][1] + ':00');
        const choices = (PCFG[currentRoom.type] || PCFG.other).groups
            .map((group) => [group.t, (preference.sel[group.g] || []).join(', ')])
            .filter(([, value]) => value);
        const rows = [
            ['Days I’m free', days.join('<br>') || '—', true],
            ['Budget', 'Up to ' + Number(preference.budget) + ' JD per person'],
            ...choices,
            [currentRoom.type === 'tourism' ? 'Region and travel' : 'Area and distance', areaSummary(preference, currentRoom.type === 'tourism')],
            ['My wish', preference.wish || 'No priority added']
        ];
        const heading = submitted ? 'Your preferences are locked.' : 'Preferences are closed.';
        const lead = submitted
            ? 'You submitted your answers, so they can’t be changed. The group’s top 3 is built from everyone’s submitted answers.'
            : 'This room has moved past preferences, so answers can no longer be added or changed.';
        return `<div class="page wrap"><a class="chip" href="${roomUrl}">← ${escapeHtml(currentRoom.name)}</a>
            <div class="prefLockedStatus mt24" role="status">${icon('lock')}<span>${submitted ? 'Submitted · locked' : 'Closed'}</span></div>
            <h1 class="mt16 prefLockedTitle" tabindex="-1">${heading}</h1><p class="mut mt16 prefLockedLead">${lead}</p>
            ${submitted ? `<div class="card mt32 prefSummaryCard"><div class="cap mut">Your answers</div><dl class="prefSummary mt16">${rows.map(([label, value, html]) =>
                `<dt>${escapeHtml(label)}</dt><dd>${html ? value.split('<br>').map(escapeHtml).join('<br>') : escapeHtml(value)}</dd>`).join('')}</dl></div>` : ''}
            <a class="btn mt32" href="${roomUrl}">Back to room</a></div>`;
    }

    // Page-local values are assigned by startup sections in their original order.
    let me, roomStart, roomEnd, queryElement;
    let navigating = false;

    function setCalendarMonth(date) {
        const year = date.getFullYear();
        const month = date.getMonth();
        calendar = {
            year,
            month,
            days: new Date(year, month + 1, 0).getDate(),
            blanks: (new Date(year, month, 1).getDay() + 6) % 7,
            label: new Intl.DateTimeFormat('en-GB', { month: 'long', year: 'numeric' }).format(date)
        };
    }

    function dateKey(day) {
        const month = String(calendar.month + 1).padStart(2, '0');
        return calendar.year + '-' + month + '-' + String(day).padStart(2, '0');
    }

    function inRoomDates(date) {
        return date >= roomStart && date <= roomEnd;
    }

    function readAvailability(availability) {
        // Older tab drafts and servers used day numbers in the room's starting month.
        const startMonth = roomStart.slice(0, 7);
        return Object.fromEntries(Object.entries(availability).map(([day, hours]) => [
            /^\d{1,2}$/.test(day) ? startMonth + '-' + day.padStart(2, '0') : day,
            [...hours]
        ]));
    }

    let queryElements, escapeHtml, initials, clamp;
    let getPageContent, iconPaths, icon, photoCatalog;
    let fallbackArtwork, unsplashUrl, person, renderAvatar;
    let renderAvatarStack, createMemberRecord, sticker, getRoomType;
    let findRoom, pageViews, PF_STEPS;
    let dateLabel, hfmt, hshort, minimumHour;
    let maximumHour, PFBG, PCFG;
    // The budget slider runs from 5 to 60 JD (pfBudget); a new answer starts in the middle.
    const BUDGET_MIN = 5, BUDGET_MAX = 60, BUDGET_MIDDLE = Math.round((BUDGET_MIN + BUDGET_MAX) / 2);
    let AREAS_AMMAN, AREAS_TRIP;
    let submitted, validAreas, next;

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
   ${(options.labels || []).map((l) => `<text x="${l[1]}" y="${l[2]}" font-family="Instrument Sans,sans-serif" font-weight="700" font-size="${l[3] || 13}" letter-spacing="1.5" fill="#6a7596" opacity=".8">${l[0]}</text>`).join('')}
   ${rad ? `<circle class="mapr" cx="${center[0]}" cy="${center[1]}" r="${rad}" fill="#3347FF" fill-opacity=".14" stroke="#3347FF" stroke-width="3" stroke-dasharray="9 8" style="transition:r .5s var(--ease)"/>` : ''}
   ${options.route ? `<path class="rt" d="${options.route}" fill="none" stroke="#3347FF" stroke-width="6" stroke-linecap="round" stroke-dasharray="1 14" style="--len:900"/>` : ''}
   ${pins.map((preference, index) => `<g class="marker" style="animation-delay:${0.3 + index * 0.18}s;transform-origin:${preference[0]}px ${preference[1]}px"><circle cx="${preference[0]}" cy="${preference[1] + 2}" r="${preference[3] || 17}" fill="#0e1630" opacity=".15"/><path d="M${preference[0]} ${preference[1]}c-14-16-22-26-22-38a22 22 0 0 1 44 0c0 12-8 22-22 38z" transform="translate(0 0)" fill="${preference[2] || '#FF6A4D'}" stroke="#fff" stroke-width="3"/><circle cx="${preference[0]}" cy="${preference[1] - 38}" r="8" fill="#fff"/>${preference[4] ? `<text x="${preference[0]}" y="${preference[1] - 34}" text-anchor="middle" font-family="Bricolage Grotesque" font-weight="800" font-size="12" fill="#0e1630">${preference[4]}</text>` : ''}</g>`).join('')}
  </svg>`;
    }

    function refreshPage() {
        saveDraft();
        renderPage();
    }

    async function navigateToPage(route) {
        if (navigating) return;
        const parts = route.split('/');
        if (parts[0] === 'room') {
            saveServerDraft().finally(() =>
                window.GatherMotion.navigate('../room/room.html?room=' + encodeURIComponent(currentRoom.id)));
            return;
        }
        if (parts[0] === 'prefs') {
            const nextStep = Math.max(1, Math.min(6, +parts[2] || 1));
            if (nextStep > step && !valid()) return;
            const previousView = content.firstElementChild;
            if (nextStep > step) {
                navigating = true;
                const controls = content.querySelectorAll('.pffoot button');
                controls.forEach(button => { button.disabled = true; });
                const saved = await saveServerDraft();
                navigating = false;
                controls.forEach(button => { button.disabled = false; });
                if (!saved || content.firstElementChild !== previousView) return;
            }
            step = nextStep;
            const url = new URL(location.href);
            url.searchParams.set('room', currentRoom.id);
            url.searchParams.set('step', step);
            history.pushState(null, '', url);
            renderPage();
            window.scrollTo({ top: 0, behavior: 'instant' });
            content.querySelector('h1')?.focus({preventScroll:true});
        }
    }

    function showToast(message) {
        document.querySelector('.toast')?.remove();
        const node = document.createElement('div');
        node.className = 'toast';
        node.role = 'status';
        node.textContent = message;
        document.body.append(node);
        setTimeout(() => node.remove(), 3000);
    }

    function openModal(markup) {
        closeModal();
        returnFocus = document.activeElement;
        const node = document.createElement('div');
        node.className = 'scrim';
        node.innerHTML =
            '<div class="modal" role="dialog" aria-modal="true">' + markup + '</div>';
        document.body.append(node);
        document.body.style.overflow = 'hidden';
        node.addEventListener('click', (event) => {
            if (event.target === node) closeModal();
        });
        node.querySelector('button,a')?.focus();
        return node;
    }

    function confetti(count) { window.GatherMotion.confetti(count); }

    function getCurrentPreferences() {
        if (!pageState.pref)
            pageState.pref = {
                // Neutral starting values: no days, the budget slider's middle, empty text.
                // Single-choice questions get their first option when the page starts (configure6Review).
                av: {},
                apply: false,
                budget: BUDGET_MIDDLE,
                sel: {},
                area: '',
                // Batch 12: no distance until the member picks one (matching does not use distance).
                radius: null,
                text: '',
                wish: '',
                cons: [],
                pfDir: 'f'
            };
        return pageState.pref;
    }

            /* ---------- shell ---------- */
    function renderPreferencesPage(id = 'r1', step = '1') {
        const room2 = findRoom(id),
            count = clamp(+step || 1, 1, 6),
            preference = getCurrentPreferences(),
            [backgroundColor, foregroundColor, backgroundFill] = PFBG[count - 1];
        const path = PF_STEPS.map(
            (value, index) =>
                `${index ? `<span class="ln ${index < count ? 'done' : ''}"><i></i></span>` : ''}<span class="nd ${index + 1 < count ? 'done' : index + 1 === count ? 'now' : ''}"><b>${index + 1 < count ? icon('check') : index + 1}</b><span>${value}</span></span>`
        ).join('');
        let inner = [pfAvail, pfBudget, pfWant, pfWhere, pfWishes, pfReview][count - 1](
            room2,
            preference
        );
        if (count === 3 && room2.type === 'tourism') inner += `<label class="guideToggle mt24 ${preference.guide?'on':''}" for="tourGuideChoice"><span class="guideToggleIcon">${icon('flag')}</span><span class="guideToggleText"><b>Add a local guide</b><small>Someone who knows the place shows the group around. You’ll contact them after the group chooses a destination.</small></span><input type="checkbox" class="sw" role="switch" id="tourGuideChoice" ${preference.guide?'checked':''}></label>`;
        if (count === 3) inner = window.GatherProviderUI.preferenceTabs(room2, preference, inner);
        const last = count === 6;
        return `<div class="pf anim-in ${preference.pfDir === 'b' ? 'back' : ''} pxc" style="background:${backgroundColor};color:${foregroundColor};--bgf:${backgroundFill}" data-step="${count}">
   <div class="pftop"><a class="chip" href="#/room/${room2.id}" style="background:#ffffffcc;color:var(--ink)">${icon('x')}Exit</a><div class="pfpath">${path}</div><span class="chip sm" style="background:#ffffffcc;color:var(--ink)">${escapeHtml(room2.name)}</span></div>
   <div class="pfbody">${inner}</div>
   <div class="pffoot"><button class="btn w" data-act="pback" data-r="${room2.id}" data-n="${count}">${icon('back')}${count === 1 ? 'Back to room' : 'Back'}</button>
    ${last ? `<button class="btn k l" data-act="psubmit" data-r="${room2.id}">Submit my preferences ${icon('check')}</button>` : `<button class="btn k l" data-act="pnext" data-r="${room2.id}" data-n="${count}">Continue ${icon('arrow')}</button>`}</div></div>`;
    }

    function goToNextPreferenceStep(button) {
        getCurrentPreferences().pfDir = 'f';
        navigateToPage(`prefs/${button.dataset.r}/${Number(button.dataset.n) + 1}`);
    }

    function goToPreviousPreferenceStep(button) {
        const count = Number(button.dataset.n);
        if (count === 1) return navigateToPage('room/' + button.dataset.r);
        getCurrentPreferences().pfDir = 'b';
        navigateToPage(`prefs/${button.dataset.r}/${count - 1}`);
    }

    function handlePjump(button) {
        getCurrentPreferences().pfDir = Number(button.dataset.n) < +currentRoute.args[1] ? 'b' : 'f';
        navigateToPage(`prefs/${currentRoute.args[0]}/${button.dataset.n}`);
    }

    function submitMemberPreferences(button) {
        const room2 = findRoom(button.dataset.r);
        const me = room2.members.find((member2) => member2.id === 'me');
        if (me) me.prefs = true;
        pageState.pref.pfDir = 'f';
        confetti(90);
        showToast('Preferences submitted — nice one');
        const all = room2.members.every((member2) => member2.prefs);
        const member = openModal(
            `<div class="center"><div style="font-size:64px">✦</div><h2 style="font-size:2.8rem;margin:10px 0">You’re in.</h2><p class="mut">${all ? 'Everyone has submitted. Time to find your top 3.' : 'Your preferences are with the group. We’ll let you know when everyone’s done.'}</p><div class="row g16 mt24" style="justify-content:center"><a class="btn w" href="#/room/${room2.id}" data-act="close">Back to room</a>${all ? `<a class="btn" href="#/combine/${room2.id}" data-act="close">Find the top 3 ${icon('arrow')}</a>` : ''}</div></div>`
        );
    }

            /* ---------- 1 · availability ---------- */
    function pfAvail(room2, preference) {
        const selected = Object.keys(preference.av).sort();
        const days = [];
        const today = new Intl.DateTimeFormat('en-CA', { timeZone: 'Asia/Amman' }).format(new Date());
        for (let index = 0; index < calendar.blanks; index++)
            days.push('<button class="off" disabled aria-hidden="true"></button>');
        for (let day = 1; day <= calendar.days; day++) {
            const key = dateKey(day);
            const on = selected.includes(key);
            const allowed = inRoomDates(key);
            days.push(
                `<button aria-pressed="${on}" aria-label="${calendar.label} ${day}" class="${!allowed ? 'off' : on ? 'on' : 'win'} " data-act="pday" data-d="${key}" ${allowed ? '' : 'disabled'}>${day}</button>`
            );
        }
        const previousMonth = dateKey(1) > roomStart.slice(0, 7) + '-01';
        const nextMonth = dateKey(calendar.days) < roomEnd;
        const monthControls = previousMonth || nextMonth
            ? `<div class="row g8"><button class="chip sm" data-act="pmonth" data-offset="-1" aria-label="Previous month" ${previousMonth ? '' : 'disabled'}>${icon('back')}</button><button class="chip sm" data-act="pmonth" data-offset="1" aria-label="Next month" ${nextMonth ? '' : 'disabled'}>${icon('arrow')}</button></div>`
            : '';
        return `<div class="cap" style="opacity:.7">Step 1 of 6</div><h1 class="pfq" style="--i:0">When are you free?</h1><p class="pfsub" style="--i:1">Tap every day that could work, then set your hours. Gather looks for the overlap with everyone else.</p>
   <div class="grid mt32" style="grid-template-columns:minmax(0,1.15fr) minmax(0,1fr);gap:28px;align-items:start;--i:2">
    <div class="cal"><div class="head"><div><b class="d" style="font-size:2rem">${calendar.label}</b><div class="sm mut">Lilac days are when the group is looking</div></div><div class="row g8 w">${monthControls}<span class="chip but">${selected.length} selected</span></div></div><div class="dow">${['Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat', 'Sun'].map((item) => `<span>${item}</span>`).join('')}</div><div class="days mt8">${days.join('')}</div></div>
    <div class="col" style="gap:14px">${selected.length ? `<label class="row g8 sm b" style="background:#ffffffcc;border-radius:99px;padding:10px 16px;width:max-content;color:var(--ink)"><button class="sw ${preference.apply ? 'on' : ''}" data-act="papply" aria-label="Apply to all"></button>Apply these hours to all selected days</label>` : ''}
     ${selected.map((day) => hoursCard(day, preference)).join('') || `<div class="hours center" style="padding:44px 20px;color:var(--ink)"><div style="font-size:42px">📅</div><h3 class="mt8">Pick a day to start</h3><p class="mut sm mt8">Choose one or more dates on the calendar, then drag the handles to set your hours.</p></div>`}</div></div>`;
    }

    function hoursCard(day, preference) {
        const [firstItem, secondItem] = preference.av[day];
        const labels = maximumHour - minimumHour;
        return `<div class="hours" style="color:var(--ink)" data-hc="${day}"><div class="row sp"><div><b class="d" style="font-size:1.6rem">${dateLabel(day, 'long')}</b><div class="d" style="font-size:1.1rem;margin-top:4px" data-lab="${day}">${hfmt(firstItem)} → ${hfmt(secondItem)}</div></div><button class="chip sm" data-act="pday" data-d="${day}" aria-label="remove">${icon('x')}</button></div>
   <div class="track" data-d="${day}"><div class="rail2"></div><div class="fill" style="left:${((firstItem - minimumHour) / labels) * 100}%;width:${((secondItem - firstItem) / labels) * 100}%"></div><div class="th" data-t="0" style="left:${((firstItem - minimumHour) / labels) * 100}%"></div><div class="th" data-t="1" style="left:${((secondItem - minimumHour) / labels) * 100}%"></div></div>
   <div class="ticks"><span>9 AM</span><span>1 PM</span><span>5 PM</span><span>9 PM</span><span>12 AM</span></div></div>`;
    }

    function toggleAvailableDay(button) {
        const day = button.dataset.d,
            preference = getCurrentPreferences();
        if (preference.av[day]) delete preference.av[day];
        else if (inRoomDates(day)) {
            const ref = Object.values(preference.av)[0];
            preference.av[day] = ref ? [...ref] : [18, 22];
        }
        refreshPage();
    }

    function handlePapply() {
        const preference = getCurrentPreferences();
        preference.apply = !preference.apply;
        if (preference.apply) {
            const ref = Object.values(preference.av)[0];
            if (ref) Object.keys(preference.av).forEach((key) => (preference.av[key] = [...ref]));
        }
        refreshPage();
    }

            // Pointer events let the same availability sliders work with mouse and touch.
    function bindTracks() {
        let drag = null;
        const labels = maximumHour - minimumHour;
        const paint = (day) => {
            const preference = getCurrentPreferences(),
                [firstItem, secondItem] = preference.av[day];
            const track = queryElement(`.track[data-d="${day}"]`);
            if (!track) return;
            const files = queryElement('.fill', track),
                sliderHandles = queryElements('.th', track);
            files.style.left = ((firstItem - minimumHour) / labels) * 100 + '%';
            files.style.width = ((secondItem - firstItem) / labels) * 100 + '%';
            sliderHandles[0].style.left = ((firstItem - minimumHour) / labels) * 100 + '%';
            sliderHandles[1].style.left = ((secondItem - minimumHour) / labels) * 100 + '%';
            const label = queryElement(`[data-lab="${day}"]`);
            if (label) label.textContent = hfmt(firstItem) + ' → ' + hfmt(secondItem);
        };
        const down = (event) => {
            const sliderHandle = event.target.closest('.th');
            if (!sliderHandle) return;
            const track = sliderHandle.closest('.track');
            drag = { d: track.dataset.d, t: Number(sliderHandle.dataset.t), tr: track };
            sliderHandle.setPointerCapture && sliderHandle.setPointerCapture(event.pointerId);
            event.preventDefault();
        };
        const move = (event) => {
            if (!drag) return;
            const bounds = drag.tr.getBoundingClientRect();
            const host = clamp(
                Math.round(minimumHour + ((event.clientX - bounds.left) / bounds.width) * labels),
                minimumHour,
                maximumHour
            );
            const preference = getCurrentPreferences();
            const value = preference.av[drag.d];
            if (drag.t === 0) value[0] = Math.min(host, value[1] - 1);
            else value[1] = Math.max(host, value[0] + 1);
            paint(drag.d);
            if (preference.apply)
                Object.keys(preference.av).forEach((key) => {
                    preference.av[key] = [...value];
                    paint(key);
                });
        };
        const up = () => {
            drag = null;
        };
        document.addEventListener('pointerdown', down);
        document.addEventListener('pointermove', move);
        document.addEventListener('pointerup', up);
        registerCleanup(() => {
            document.removeEventListener('pointerdown', down);
            document.removeEventListener('pointermove', move);
            document.removeEventListener('pointerup', up);
        });
    }

            /* ---------- 2 · budget ---------- */
    // Batch 12: other members' budgets are private. Only the server's group summary (the lowest *submitted* budget)
    // is shown, with how many have answered. No made-up numbers and no static demo places.
    function groupBudgetCap(room2, mine) {
        const group = room2.preferences?.group;
        return group && Number(group.budget) > 0 ? Math.min(mine, Number(group.budget)) : mine;
    }

    function groupBudgetNote(room2) {
        const group = room2.preferences?.group;
        if (!group || !(Number(group.budget) > 0)) return 'No one has submitted a budget yet.';
        return `Lowest submitted budget so far: ${Number(group.budget)} JD (${group.submitted} of ${group.joined} answered).`;
    }

    function pfBudget(room2, preference) {
        const others = room2.members.filter(member => member.id !== 'me' && member.joined);
        const caption = groupBudgetCap(room2, preference.budget);
        return `<div class="cap" style="opacity:.7">Step 2 of 6</div><h1 class="pfq">What’s your budget?</h1><p class="pfsub">The most you’d happily spend, per person. Your own number stays private.</p>
   <div class="grid mt32" style="grid-template-columns:minmax(0,1.2fr) minmax(0,1fr);gap:34px;align-items:center">
    <div><div class="cap" style="opacity:.7">Up to</div><div class="bignum"><span id="bnum">${preference.budget}</span><small>JD<br>per person</small></div>
     <input class="rangebig mt24" id="brange" type="range" min="5" max="60" step="1" value="${preference.budget}" style="--v:${((preference.budget - 5) / 55) * 100}%"><div class="ticks" style="color:var(--ink);opacity:.7"><span>5 JD</span><span>20</span><span>40</span><span>60 JD</span></div>
     <div class="row g8 mt24" style="background:#ffffffcc;border-radius:20px;padding:14px 18px">${icon('lock')}<span class="sm b" style="color:var(--ink)">The lowest budget in the group sets the limit. Places above it score lower, and nothing over 1.5× that limit is suggested.</span></div></div>
    <div class="card" style="color:var(--ink);rotate:1.5deg"><div class="row sp"><b class="d" style="font-size:1.4rem">Group limit</b><span class="chip but">up to <b id="gcap">${caption}</b> JD</span></div>
      <div class="dots mt16" id="bdots">${others.map((member) => `<div class="d" title="${escapeHtml(member.name)}" style="background:var(--lil);display:grid;place-items:center;font:800 15px var(--disp)">${escapeHtml(member.name.split(' ')[0][0] || '?')}<span style="position:absolute;bottom:-18px;font:600 10px var(--body)">${member.prefs ? 'answered' : 'waiting'}</span></div>`).join('')}<div class="d" style="background:var(--ink);color:#fff;display:grid;place-items:center;font:800 15px var(--disp)">You<span id="mybud" style="position:absolute;bottom:-18px;font:600 10px var(--body);color:var(--ink)">${preference.budget}</span></div></div>
      <p class="sm mut" id="gnote" style="margin-top:40px">${escapeHtml(groupBudgetNote(room2))} Other people’s budgets are never shown.</p></div></div>`;
    }

            /* ---------- 3 · what do you want ---------- */
    function pfWant(room2, preference) {
        const settings = PCFG[room2.type] || PCFG.other;
        return `<div class="cap" style="opacity:.7">Step 3 of 6 · ${getRoomType(room2).short}</div><h1 class="pfq">${settings.q}</h1><p class="pfsub">Tap everything that sounds good. Selections feed the soft wishes — more overlap, higher match.</p>
   ${settings.groups.map((gallery) => `<div class="lbl">${gallery.t}${gallery.multi ? '<small>pick any</small>' : '<small>pick one</small>'}</div>${gallery.g === 'act' ? '<p class="sm mut" style="margin:-8px 0 16px">Sports & courts includes padel, football, tennis and more. Pick broad interests or stay open to anything.</p>' : ''}${gallery.kind === 'pick' ? `<div class="grid" style="grid-template-columns:repeat(auto-fill,minmax(190px,1fr));gap:16px">${gallery.o.map((options, index) => `<button class="pick ${(preference.sel[gallery.g] || []).includes(options[0]) ? 'on' : ''}" data-act="psel" data-g="${gallery.g}" data-k="${options[0]}" data-m="${gallery.multi ? 1 : 0}" style="--i:${index}">${photo(options[1], { w: 500, inner: '<div class="shade"></div>' })}<span class="ck">${icon('check')}</span><span class="sp">✦</span><div><h4>${options[0]}</h4></div></button>`).join('')}</div>` : `<div class="bigtog">${gallery.o.map((options) => `<button class="${(preference.sel[gallery.g] || []).includes(options[0]) ? 'on' : ''}" data-act="psel" data-g="${gallery.g}" data-k="${options[0]}" data-m="${gallery.multi ? 1 : 0}">${icon(options[1])}${options[0]}</button>`).join('')}</div>`}`).join('')}`;
    }

    function selectPreferenceOption(button) {
        const preference = getCurrentPreferences(),
            gallery = button.dataset.g,
            key = button.dataset.k,
            firstItem = preference.sel[gallery] || (preference.sel[gallery] = []);
        const index = firstItem.indexOf(key);
        if (button.dataset.m === '1') {
            index >= 0 ? firstItem.splice(index, 1) : firstItem.push(key);
        } else preference.sel[gallery] = [key];
        refreshPage();
    }

    // Batch 12: distance is optional. km for local plans (2–40), minutes for trips (30–300, shown as hours).
    function distanceScale(trip) { return trip ? { min: 30, max: 300, step: 15, mid: 120 } : { min: 2, max: 40, step: 1, mid: 12 }; }
    function distanceLabel(value, trip) {
        if (!value) return 'Any';
        if (!trip) return String(value);
        return value % 60 === 0 ? value / 60 + ' h' : value < 60 ? value + ' min' : Math.floor(value / 60) + ' h ' + (value % 60) + ' min';
    }
    function distanceRadius(value, trip) {
        const scale = distanceScale(trip);
        return value ? 13 + ((value - scale.min) / (scale.max - scale.min)) * 247 : 0.01;
    }

    function pfWhere(room2, preference) {
        const trip = room2.type === 'tourism',
            areas = trip ? AREAS_TRIP : areasFor(room2);
        const scale = distanceScale(trip), sliderValue = preference.radius || scale.max; // "Any" sits at the far end
        const currentValue = areas.find((firstItem) => firstItem[0] === preference.area) || areas[0];
        const canvasWidth = 700,
            canvasHeight = 480;
        const cx = (currentValue[1] / 100) * canvasWidth,
            cy = (currentValue[2] / 100) * canvasHeight;
        return `<div class="cap" style="opacity:.8">Step 4 of 6</div><h1 class="pfq">${trip ? 'Which part of Jordan?' : 'Where do you want to be?'}</h1><p class="pfsub" style="color:#fff">${trip ? 'Choose a region to explore and how far you would travel within it.' : 'Pick the area you like most and how far you’d go.'}</p>
   <div class="grid mt32" style="grid-template-columns:minmax(0,1.5fr) minmax(0,1fr);gap:28px;align-items:start">
    <div class="mapbox" style="height:min(540px,62vh);box-shadow:0 30px 70px #0006">${mapSvg({ w: canvasWidth, h: canvasHeight, center: [cx, cy], radius: distanceRadius(preference.radius, trip), pins: [[cx, cy + 4, '#FF6A4D']], labels: areas.map((firstItem) => [firstItem[0].toUpperCase(), (firstItem[1] / 100) * canvasWidth - 30, (firstItem[2] / 100) * canvasHeight + 34, 11]) })}
      ${areas.map((firstItem) => `<button class="chip sm ${firstItem[0] === currentValue[0] ? 'ink' : ''}" data-act="parea" data-a="${firstItem[0]}" style="position:absolute;left:${firstItem[1]}%;top:${firstItem[2]}%;translate:-50% -50%;${firstItem[0] === currentValue[0] ? 'opacity:0' : 'background:#fff;color:var(--ink);box-shadow:0 6px 16px #0003'}">${firstItem[0]}</button>`).join('')}
      <div class="hud" style="left:16px;bottom:16px">${sticker(icon('pin') + ' ' + currentValue[0], '', 'background:var(--but);color:var(--ink)')}</div></div>
    <div class="col" style="gap:18px"><div class="card" style="color:var(--ink)"><div class="cap mut">${trip ? 'Region' : 'Preferred area'}</div><b class="d" style="font-size:2.4rem;display:block;margin:8px 0 18px">${currentValue[0]}</b>
      <div class="row sp"><div class="cap mut">${trip ? 'Longest drive you’d do' : 'How far will you go?'}</div><button class="chip sm ${preference.radius ? '' : 'ink'}" data-act="pnodist">${trip ? 'Any time' : 'Any distance'}</button></div>
      <div class="bignum" style="font-size:5rem;margin:6px 0 10px"><span id="rlab">${distanceLabel(preference.radius, trip)}</span><small id="runit" style="font-size:.28em">${preference.radius && !trip ? 'km' : ''}</small></div>
      <input class="rangebig" id="rrange" type="range" min="${scale.min}" max="${scale.max}" step="${scale.step}" value="${sliderValue}" aria-valuetext="${distanceLabel(preference.radius, trip)}" style="--v:${((sliderValue - scale.min) / (scale.max - scale.min)) * 100}%"><div class="ticks"><span>${trip ? '30 min' : '2 km'}</span><span>${trip ? '2.5 h' : '20 km'}</span><span>${trip ? '5 h' : '40 km'}</span></div></div>
     <div class="row g8" style="background:#ffffff26;border-radius:20px;padding:14px 18px">${icon('compass')}<span class="sm b">Optional. It is shared with your group, but Gather doesn’t measure distances or travel times, so it doesn’t filter places.</span></div></div></div>`;
    }

    // Neighbourhood chips exist only for Amman; every other city gets "Anywhere in <city>" plus the room's own area.
    function areasFor(room) {
        const city = room.city || 'the city';
        const anywhere = [['Anywhere in ' + city, 50, 50]];
        if (city === 'Amman') return [...anywhere.map(([name]) => [name, 44, 86]), ...AREAS_AMMAN];
        const roomArea = (room.area || '').trim();
        return roomArea && roomArea !== city ? [...anywhere, [roomArea, 50, 28]] : anywhere;
    }

    function areaSummary(preference, trip) {
        const area = (preference.area || '').trim();
        const distance = preference.radius ? (trip ? 'up to ' + distanceLabel(preference.radius, true) + ' away' : 'within ' + preference.radius + ' km') : '';
        return [area || (trip ? 'Anywhere in Jordan' : 'No area preference'), distance].filter(Boolean).join(' · ');
    }

    function handleParea(button) {
        // "Anywhere in <city>" / "Anywhere in Jordan" means no area preference; trip regions are mapped by the server.
        const anywhere = button.dataset.a.startsWith('Anywhere in ');
        getCurrentPreferences().area = anywhere ? '' : button.dataset.a;
        refreshPage();
    }

            // This is the existing local keyword parser; it does not call an AI service.
    function pfWishes(room, preference) {
        const wish = preference.wish || '';
        return `<div class="cap">Step 5 of 6</div><h1 class="pfq">What matters most this time?</h1>
   <p class="pfsub">Gather gives this more weight when it picks the top 3.</p>
   <div class="aibox mt24" style="color:var(--ink)">
     <label class="chip sm lil" for="wishtext">${icon('spark')}Your priority <span class="xs mut">· Optional</span></label>
     <textarea id="wishtext" maxlength="300" aria-describedby="wishcount" placeholder="For example: I just want to be outdoors, food doesn't matter much.">${escapeHtml(wish)}</textarea>
     <div class="row" style="justify-content:flex-end"><span class="xs mut" id="wishcount">${wish.length}/300</span></div>
   </div>`;
    }

            /* ---------- 6 · review ---------- */
    function pfReview(room2, preference) {
        const renderAvatar2 = Object.keys(preference.av).sort()
            .map((day) => `${dateLabel(day)} · ${hshort(preference.av[day][0])} – ${hshort(preference.av[day][1])}`);
        const cfgg = (PCFG[room2.type] || PCFG.other).groups.map((gallery) => gallery.g);
        const mine = cfgg.filter((gallery) => gallery !== 'diet').flatMap((gallery) => preference.sel[gallery] || []);
        const row = (key, value, count, iconName) =>
            `<div class="sec2"><span class="cap">${key}</span><div class="v">${value}</div><button class="ed" data-act="pjump" data-n="${count}">Edit</button></div>`;
        return `<div class="cap" style="opacity:.7">Step 6 of 6</div><h1 class="pfq">Looks right?</h1><p class="pfsub">One last look before you send it to the room.</p>
   <div class="grid mt32" style="grid-template-columns:minmax(0,1.3fr) minmax(0,.7fr);gap:30px;align-items:start"><div class="pcn" style="color:var(--ink)"><span class="stamp" style="position:absolute;right:26px;top:22px;color:var(--cob);font-size:1rem;rotate:6deg">your plan</span><div class="cap mut" style="margin-bottom:6px">Your plan preferences</div>
     ${row('Available', renderAvatar2.join('<br>') || '—', 1)}${row('Budget', 'Up to ' + preference.budget + ' JD', 2)}${row('Interests', mine.join(' · ') || '—', 3)}${row('Area', escapeHtml(areaSummary(preference, room2.type === 'tourism')), 4)}${row('Priority', escapeHtml(preference.wish?.trim() || 'No priority added'), 5)}${preference.wish?.trim() ? '<div class="sec2 wishPreview" id="wishPreview" hidden></div>' : ''}</div>
    <div class="col" style="gap:16px"><div class="card ink" style="rotate:-2deg"><span class="cap" style="opacity:.7">What happens next</span><ol class="rail mt16" style="padding:0">${['Your answers join the room', 'Gather combines the group', 'Top 3 places appear', 'Everyone votes'].map((target, index) => `<li class="${index === 0 ? 'now' : ''}"><span class="mk">${index + 1}</span><b style="color:#fff;font-size:14px">${target}</b></li>`).join('')}</ol></div><div class="row g8 sm b" style="color:var(--ink)">${icon('lock')}You can edit until you submit. Then your answers are locked.</div></div></div>`;
    }

    // Q1: "We understood your wish as…". Shown only when the AI read it; hidden when AI is off or fails.
    const wishPreviews = new Map();
    const wishParts = { dates: 'Dates', hours: 'Time', budget: 'Budget', city: 'Area', interests: 'Interests', setting: 'Setting' };
    const wishLevels = { high: 'important', medium: 'a bit important', dont_care: 'doesn’t matter' };
    async function showWishPreview(text) {
        const host = queryElement('#wishPreview');
        if (!host || !text) return;
        if (!wishPreviews.has(text)) {
            wishPreviews.set(text, window.gatherPost('/api/ai/wish-preview', { text }).then((answer) => answer?.labels || null).catch(() => null));
        }
        const labels = await wishPreviews.get(text);
        const chips = Object.entries(labels || {}).filter(([part, level]) => wishParts[part] && wishLevels[level])
            .map(([part, level]) => `<span class="chip sm lil">${wishParts[part]}: ${wishLevels[level]}</span>`);
        if (!chips.length || !host.isConnected) return;
        host.innerHTML = `<span class="cap">We understood your priority as</span><div class="row g8 w mt8">${chips.join('')}</div><p class="xs mut mt8">Read by AI. If it looks wrong, edit your priority.</p>`;
        host.hidden = false;
    }

    function initializePreferenceControls2(id, step) {
        if (+step === 1) bindTracks();
        if (+step === 6) showWishPreview((getCurrentPreferences().wish || '').trim());
        const preference = getCurrentPreferences();
        preference.pfDir = 'f';
    }

    function valid() {
        const preference = getCurrentPreferences();
        const okay =
            Object.keys(preference.av).length > 0 &&
            Object.values(preference.av).every(
                (hours) =>
                    Array.isArray(hours) &&
                    hours[0] >= minimumHour &&
                    hours[1] <= maximumHour &&
                    hours[1] > hours[0]
            );
        const outside = Object.keys(preference.av).some(day => !inRoomDates(day));
        if (!okay || outside) {
            const error = document.querySelector('#prefError');
            if (error)
                error.textContent = outside
                    ? 'Choose availability within the room’s dates. Go back to Availability to remove any other days.'
                    : step === 1
                        ? 'Choose at least one day and a valid time range.'
                        : 'Go back to Availability and choose at least one day and a valid time range.';
            return false;
        }
        return true;
    }

    function goToNextPreferenceStep2(button) {
        next(button);
    }

    async function submitMemberPreferences2(button) {
        if (!valid() || isLocked()) return;
        const sure = await window.gatherConfirm({
            title: 'Submit your preferences?',
            text: 'After you submit, your answers are locked and can’t be changed. The group’s top 3 is built from them.',
            confirm: 'Submit preferences',
            keep: 'Keep editing'
        });
        if (!sure) return;
        button.disabled = true;
        try {
            // Only my own answers go to the server; it saves them for the signed-in member.
            await repository.save(currentRoom.id, preferencesPayload(true));
            lastSavedDraft = JSON.stringify(preferencesPayload(false));
            clearUnsent();
            me.prefs = true;
            submitted = true;
            renderPage();
            const progress = (await repository.preferences(currentRoom.id).catch(() => null))?.progress;
            confetti(90);
            const all = Boolean(progress) && progress.pendingInvites === 0 && progress.submitted >= progress.joined;
            // Only the manager starts matching (D9).
            const manager = Boolean(me.host);
            const dialog = openModal(
                `<div class="center"><div style="font-size:64px">✦</div><h2 style="font-size:2.8rem;margin:10px 0">You’re in.</h2><p class="mut">${all ? (manager ? 'Everyone has submitted. Time to find your top 3.' : 'Everyone has submitted. The room manager will find the top 3.') : 'Your preferences are locked in. We’ll let you know when everyone’s done.'}</p><div class="row g16 mt24" style="justify-content:center"><a class="btn w" href="../room/room.html?room=${encodeURIComponent(currentRoom.id)}">Back to room</a>${all && manager ? `<a class="btn" href="../combine/combine.html?room=${encodeURIComponent(currentRoom.id)}">Find the top 3 ${icon('arrow')}</a>` : ''}</div></div>`
            );
            dialog
                .querySelector('.modal')
                .setAttribute('aria-label', 'Preferences submitted');
            showToast('Preferences submitted — nice one');
        } catch (error) {
            console.error(error);
            // 409: already submitted (another tab). 400: preferences are closed. Either way, show what the server has.
            showToast(error.message || 'Preferences could not be saved. Please try again.');
            if (error.status === 409 || error.status === 400) await reloadSavedAnswers();
            else button.disabled = false;
        }
    }

    function closeDialogFromButton() {
        return closeModal();
    }
    function configurePageHelpers() {
/* ================= GATHER — core ================= */
        queryElement = (selector, rootElement = document) => rootElement.querySelector(selector);
        queryElements = (selector, rootElement = document) => [...rootElement.querySelectorAll(selector)];

        escapeHtml = (text) =>
            String(text ?? '').replace(
                /[&<>"]/g,
                (color) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' })[color]
            );

        initials = (fullName) =>
            fullName
                .split(' ')
                .map((width) => width[0])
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
            book: '<path d="M12 5v15M3 4c4-1 6 0 9 2 3-2 5-3 9-2v15c-4-1-6 0-9 2-3-2-5-3-9-2z"/>',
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

        person = (id) => people[id] || { id, name: id, c: 0 };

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

        sticker = (text, classes = '', style = '') =>
            `<span class="sticker ${classes}" style="${style}">${text}</span>`;

        getRoomType = (room) => gatherTypes[room.type] || gatherTypes.other;

        findRoom = (id) => rooms.find((room) => room.id === id) || currentRoom;

        pageViews = {};

        PF_STEPS = [
            'Availability',
            'Budget',
            'Preferences',
            'Location',
            'Priority',
            'Review'
        ];

        dateLabel = (day, weekday = 'short') =>
            new Intl.DateTimeFormat('en-GB', { weekday, day: 'numeric', month: 'short' })
                .format(new Date(day + 'T12:00:00'));

        hfmt = (host) => {
            host = Math.round(host);
            if (host === 24 || host === 0) return '12:00 AM';
            const item = host % 12 || 12;
            return item + ':00 ' + (host >= 12 ? 'PM' : 'AM');
        };

        hshort = (host) => {
            host = Math.round(host);
            if (host === 24) return '12 AM';
            const item = host % 12 || 12;
            return item + (host >= 12 ? ' PM' : ' AM');
        };

        minimumHour = 9;
        maximumHour = 24;

        PFBG = [
            ['var(--lil)', 'var(--ink)', '#C9C2FF'],
            ['var(--but)', 'var(--ink)', '#FFE17A'],
            ['var(--mint)', 'var(--ink)', '#8CE7C0'],
            ['var(--cob)', '#fff', '#3347FF'],
            ['var(--coral)', 'var(--ink)', '#FF6A4D'],
            ['var(--but)', 'var(--ink)', '#FFE17A']
        ];

        PCFG = {
            restaurant: {
                q: 'What are you in the mood for?',
                groups: [
                    {
                        g: 'cuisine',
                        t: 'Cuisine',
                        multi: 1,
                        kind: 'pick',
                        o: [
                            ['Levantine', 'mezze'],
                            ['Grill', 'platter'],
                            ['Vegetarian', 'falafel'],
                            ['Street food', 'market1'],
                            ['Café & dessert', 'coffee2'],
                            ['Anything', 'friends1']
                        ]
                    },
                    {
                        g: 'diet',
                        t: 'Dietary needs',
                        multi: 1,
                        kind: 'tog',
                        o: [
                            ['Vegetarian options', 'food'],
                            ['Vegan', 'heart'],
                            ['Gluten-free', 'tag'],
                            ['Allergies', 'bell']
                        ]
                    },
                    {
                        g: 'mood',
                        t: 'Atmosphere',
                        multi: 1,
                        kind: 'pick',
                        o: [
                            ['Quiet', 'cafe'],
                            ['Lively', 'friends2'],
                            ['Rooftop', 'skyline'],
                            ['Garden', 'terrace']
                        ]
                    },
                    {
                        g: 'env',
                        t: 'Indoor or outdoor',
                        kind: 'tog',
                        o: [
                            ['Indoor', 'home'],
                            ['Outdoor', 'sun'],
                            ['Either', 'shuffle']
                        ]
                    }
                ]
            },
            activity: {
                q: 'What gets you moving?',
                groups: [
                    {
                        g: 'act',
                        t: 'Activity interests',
                        multi: 1,
                        kind: 'pick',
                        o: window.GatherProviders.activityCategories()
                    },
                    {
                        g: 'inout',
                        t: 'Indoor or outdoor',
                        kind: 'tog',
                        o: [
                            ['Indoor', 'home'],
                            ['Outdoor', 'sun'],
                            ['Either', 'shuffle']
                        ]
                    },
                    {
                        g: 'level',
                        t: 'Intensity',
                        kind: 'tog',
                        o: [
                            ['Chill', 'moon'],
                            ['Moderate', 'run'],
                            ['Intense', 'flag']
                        ]
                    }
                ]
            },
            tourism: {
                q: 'What do you want to see?',
                groups: [
                    {
                        g: 'kind',
                        t: 'What draws you in',
                        multi: 1,
                        kind: 'pick',
                        o: [
                            ['History', 'ruins2'],
                            ['Culture', 'museum2'],
                            ['Nature', 'forest'],
                            ['Food', 'market1'],
                            ['Adventure', 'desert1'],
                            ['Relaxation', 'deadsea'],
                            ['Landmarks', 'castle'],
                            ['Hidden gems', 'mural']
                        ]
                    },
                    {
                        g: 'len',
                        t: 'How long',
                        kind: 'tog',
                        o: [
                            ['Half day', 'clock'],
                            ['Full day', 'sun'],
                            ['Weekend', 'moon']
                        ]
                    },
                    {
                        g: 'walk',
                        t: 'Walking level',
                        kind: 'tog',
                        o: [
                            ['Easy', 'heart'],
                            ['Moderate', 'run'],
                            ['Hard', 'mountain']
                        ]
                    }
                ]
            },
            other: {
                q: 'Make room for your next big moment.',
                groups: [
                    { g: 'occasion', t: 'What brings you together?', kind: 'tog',
                      o: [['Birthday', 'gift'], ['Graduation', 'star'], ['Study session', 'book'], ['Family gathering', 'users']] },
                    { g: 'space', t: 'Your kind of space', multi: 1, kind: 'pick',
                      o: [['Private venue', 'friends2'], ['Study house', 'cafe'], ['Garden', 'terrace'], ['Rooftop', 'skyline'], ['Café', 'coffee2']] },
                    { g: 'support', t: 'How much help would you like?', kind: 'tog',
                      o: [['Space only', 'home'], ['Decorations & setup', 'gift'], ['Full event planning', 'spark']] },
                    { g: 'vibe', t: 'Set the mood', multi: 1, kind: 'tog',
                      o: [['Calm & focused', 'book'], ['Cozy & relaxed', 'moon'], ['Lively & festive', 'star']] },
                    { g: 'inout', t: 'Indoor or outdoor', kind: 'tog',
                      o: [['Indoor', 'home'], ['Outdoor', 'sun'], ['Either', 'shuffle']] }
                ]
            }
        };
    }

    function configureShell() {

            /* ---------- shell ---------- */
        pageViews.prefs = renderPreferencesPage;

        actionHandlers.pnext = goToNextPreferenceStep;

        actionHandlers.pback = goToPreviousPreferenceStep;

        actionHandlers.pjump = handlePjump;

        actionHandlers.psubmit = submitMemberPreferences;
    }

    function configure1Availability() {

        actionHandlers.pday = toggleAvailableDay;
        actionHandlers.pmonth = (button) => {
            setCalendarMonth(new Date(calendar.year, calendar.month + Number(button.dataset.offset), 1));
            renderPage();
            content.querySelector('.days button:not(:disabled)')?.focus();
        };

        actionHandlers.papply = handlePapply;
    }

    function configure2Budget() {

        document.addEventListener('input', (event) => {
            if (event.target.id === 'brange') {
                const preference = getCurrentPreferences();
                preference.budget = +event.target.value;
                event.target.style.setProperty('--v', ((preference.budget - 5) / 55) * 100 + '%');
                queryElement('#bnum').textContent = preference.budget;
                queryElement('#mybud').textContent = preference.budget;
                queryElement('#gcap').textContent = groupBudgetCap(currentRoom, preference.budget);
            }
            if (event.target.id === 'rrange') {
                const preference = getCurrentPreferences();
                const trip = currentRoom.type === 'tourism', scale = distanceScale(trip);
                preference.radius = +event.target.value;
                event.target.style.setProperty('--v', ((preference.radius - scale.min) / (scale.max - scale.min)) * 100 + '%');
                event.target.setAttribute('aria-valuetext', distanceLabel(preference.radius, trip));
                const color = queryElement('.mapr');
                color && color.setAttribute('r', distanceRadius(preference.radius, trip));
                const l = queryElement('#rlab');
                l && (l.textContent = distanceLabel(preference.radius, trip));
                const unit = queryElement('#runit');
                unit && (unit.textContent = trip ? '' : 'km');
                queryElement('[data-act=pnodist]')?.classList.remove('ink');
            }
        });
    }

    function configure3WhatDoYouWant() {

        actionHandlers.psel = selectPreferenceOption;
    }

    function configure4Location() {

            /* ---------- 4 · location ---------- */
        AREAS_AMMAN = [
            ['Jabal Amman', 48, 42],
            ['Abdoun', 28, 60],
            ['Downtown', 64, 64],
            ['Jabal Weibdeh', 62, 30],
            ['Sweifieh', 18, 76],
            ['Khalda', 16, 28]
        ];

        AREAS_TRIP = [
            ['Amman', 50, 60],
            ['Zarqa', 68, 36],
            ['Irbid', 32, 20],
            ['Madaba', 34, 82]
        ];

        AREAS_TRIP = [['Anywhere in Jordan',45,48],['North Jordan',30,22],['Central Jordan',48,50],['South Jordan',60,82]];
        actionHandlers.parea = handleParea;
        actionHandlers.pnodist = () => { getCurrentPreferences().radius = null; refreshPage(); };
    }

    function configure6Review() {

        pageInitializers.prefs = initializePreferenceControls2;

        // A new answer starts with no days chosen; the calendar still shows the room's window in lilac.
        getCurrentPreferences();

        submitted = Boolean(serverPreferences?.mine?.submitted);
        getCurrentPreferences().guide ??= Boolean(currentRoom.guide);
        // The room stores its region as north / central / south; the page shows "North Jordan" etc.
        // A trip with no region starts at "anywhere" (''), not at an invented region.
        if(currentRoom.type === 'tourism') getCurrentPreferences().area =
            Object.keys(TRIP_REGIONS).find((label) => TRIP_REGIONS[label] === currentRoom.region) || '';

        // My saved draft or submitted answers come from the server, not from this browser.
        applySavedAnswers();

        const preference = getCurrentPreferences();
        if (currentRoom.type === 'activity') preference.sel.act = [...new Set((preference.sel.act || []).map(window.GatherProviders.activityGroup))];
        for (const group of (PCFG[currentRoom.type] || PCFG.other).groups) {
            const valid = group.o.map(option => option[0]);
            preference.sel[group.g] = (preference.sel[group.g] || []).filter(value => valid.includes(value));
            // A skipped "pick one" question: "Either" where it exists (indoor/outdoor), so it costs no points; else the first option.
            if (!group.multi && !preference.sel[group.g].length) preference.sel[group.g] = [valid.includes('Either') ? 'Either' : valid[0]];
        }
        validAreas = currentRoom.type === 'tourism' ? AREAS_TRIP : areasFor(currentRoom);
        // Submitted answers are shown exactly as saved. A draft area this city doesn't offer (for example an Amman
        // neighbourhood in an Irbid room) becomes "no area preference", never a silently chosen neighbourhood.
        const draftArea = getCurrentPreferences().area;
        if (!isLocked() && draftArea && !validAreas.some((area) => area[0] === draftArea)) getCurrentPreferences().area = '';

        // What the server already has: moving between steps without changes saves nothing.
        if (serverPreferences?.mine) lastSavedDraft = JSON.stringify(preferencesPayload(false));
        // Then changes made in this tab that never reached the server.
        restoreUnsent();
    }

    function configureBrowserPersistence() {

        // Drafts live on the server (saveServerDraft, on each step change); edits in between are buffered.
        saveDraft = bufferUnsent;

        next = actionHandlers.pnext;

        actionHandlers.pnext = goToNextPreferenceStep2;

        actionHandlers.psubmit = submitMemberPreferences2;

        actionHandlers.close = closeDialogFromButton;
    }

    // Clear previous timers/listeners before rebuilding a step to avoid duplicate animations.
    function configurePageRendering() {

        renderPage = () => {
            // The same suspension check as room.js (adminStatus comes from /api/rooms).
            if (currentRoom.adminStatus === 'Suspended') {
                content.innerHTML = '<div class="page wrap"><h1>This room is suspended</h1><p class="mut mt16">The room is unavailable while it is under admin review.</p><a class="btn mt24" href="../rooms/rooms.html">Back to rooms</a></div>';
                return;
            }
            cleanupCallbacks.forEach((clean) => clean());
            cleanupCallbacks = [];
            if (isLocked()) {
                content.innerHTML = lockedView();
                return;
            }
            window.GatherPlanContext.set(currentRoom);
            currentRoute.args = [currentRoom.id, String(step)];
            content.innerHTML = pageViews.prefs(currentRoom.id, String(step));
            const body = content.querySelector('.pfbody');
            body.insertAdjacentHTML(
                'beforeend',
                '<p class="pfError" id="prefError" role="alert"></p>'
            );
            content
                .querySelectorAll('a[href^="#/room/"]')
                .forEach(
                    (link) =>
                        (link.href = '../room/room.html?room=' + encodeURIComponent(currentRoom.id))
                );
            content.querySelector('h1')?.setAttribute('tabindex', '-1');
            content.querySelectorAll('.pfpath .nd').forEach((node, index) => {
                node.setAttribute('aria-current', index + 1 === step ? 'step' : 'false');
            });
            content
                .querySelectorAll('[data-act=psel]')
                .forEach((button) => {
                    button.setAttribute('aria-pressed', button.classList.contains('on'));
                    button.setAttribute('aria-label', button.dataset.k);
                });
            content
                .querySelector('#brange')
                ?.setAttribute('aria-label', 'Maximum budget per person in JD');
            content
                .querySelector('#rrange')
                ?.setAttribute(
                    'aria-label',
                    currentRoom.type === 'tourism'
                        ? 'Maximum travel time in minutes'
                        : 'Maximum distance in kilometres'
                );
            content.querySelectorAll('.track .th').forEach((handle) => {
                const day = handle.closest('.track').dataset.d;
                handle.tabIndex = 0;
                handle.setAttribute('role', 'slider');
                handle.setAttribute(
                    'aria-label',
                    (Number(handle.dataset.t) === 0 ? 'Start' : 'End') +
                        ' time for ' +
                        dateLabel(day, 'long')
                );
                handle.setAttribute('aria-valuemin', minimumHour);
                handle.setAttribute('aria-valuemax', maximumHour);
                handle.setAttribute('aria-valuenow', getCurrentPreferences().av[day][Number(handle.dataset.t)]);
            });
            pageInitializers.prefs(currentRoom.id, String(step));
        };

        content.addEventListener('click', (event) => {
            const button = event.target.closest('[data-act]');
            if (button) {
                actionHandlers[button.dataset.act]?.(button);
                saveDraft();
            }
        });

        document.addEventListener('input', (event) => {
            if (event.target.id === 'wishtext') {
                const preference = getCurrentPreferences();
                preference.wish = event.target.value;
                const count = queryElement('#wishcount');
                count && (count.textContent = event.target.value.length + '/300');
            }
            if (event.target.id === 'tourGuideChoice') {
                getCurrentPreferences().guide = event.target.checked;
                event.target.closest('.guideToggle')?.classList.toggle('on', event.target.checked);
            }
            if (content.contains(event.target)) {
                saveDraft();
            }
        });

        document.addEventListener('pointerup', () => saveDraft());

        content.addEventListener('keydown', (event) => {
            const handle = event.target.closest('.th');
            if (
                !handle ||
                !['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown'].includes(event.key)
            )
                return;
            event.preventDefault();
            const day = handle.closest('.track').dataset.d,
                index = Number(handle.dataset.t),
                values = getCurrentPreferences().av[day];
            let amount;
            if (['ArrowRight', 'ArrowUp'].includes(event.key)) {
                amount = 1;
            } else {
                amount = -1;
            }
            values[index] =
                index === 0
                    ? clamp(values[index] + amount, minimumHour, values[1] - 1)
                    : clamp(values[index] + amount, values[0] + 1, maximumHour);
            if (getCurrentPreferences().apply)
                Object.keys(getCurrentPreferences().av).forEach((key) => (getCurrentPreferences().av[key] = [...values]));
            saveDraft();
            renderPage();
            content
                .querySelector('.track[data-d="' + day + '"] .th[data-t="' + index + '"]')
                .focus();
        });

        window.addEventListener('popstate', () => {
            step = Math.max(
                1,
                Math.min(6, +new URLSearchParams(location.search).get('step') || 1)
            );
            renderPage();
        });

        renderPage();
    }

    window.GatherProviders.ready.then(initializePage);
})();
