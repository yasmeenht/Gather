/* Provider details stay inside the planning journey: cards, voting and final plans. */
(() => {
    'use strict';
    const providers = window.GatherProviders;
    const escape = value => String(value ?? '').replace(/[&<>"']/g, character =>
        ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[character]);
    let currentProvider, returnFocus, currentRoomId, requestPlan, destinationName;
    let previousOverflow = null;
    let guidePlaceFilter = '';
    let guideLanguageFilter = '';
    let reservationStatuses = new Map();
    let reservationRoomId;
    let statusFetch = 0;

    // "2026-12-12" → "Sat 12 Dec" (built as a local date so the day does not shift).
    function dayLabel(isoDate) {
        const [year, month, day] = String(isoDate || '').split('-').map(Number);
        return day ? new Date(year, month - 1, day).toLocaleDateString('en-GB', { weekday: 'short', day: 'numeric', month: 'short' }) : '';
    }

    /* ---------- CARD ACTIONS ---------- */
    function detailsButton(item) {
        const provider = providers.findProvider(item);
        if (!provider) return '';
        const label = provider.type === 'restaurant' ? 'Photos & menu' : 'Photos & details';
        return `<button type="button" class="provider-open" data-provider-open="${escape(provider.id)}">${label} <span aria-hidden="true">↗</span></button>${item.session ? `<span class="chip sm mint" style="margin:8px 0;color:var(--ink)">Session: ${escape(dayLabel(item.session.date))} · ${escape(item.session.time)}</span>` : ''}`;
    }

    function imageAttributes(item) {
        const provider = providers.findProvider(item);
        if (!provider) return '';
        const label = provider.type === 'restaurant' ? 'View photos & menu' : 'View photos & details';
        return `role="button" tabindex="0" data-provider-open="${escape(provider.id)}" data-provider-label="${label}" aria-label="${label}: ${escape(provider.name)}"`;
    }

    function previewImage(photo, caption = '') {
        const url = window.GatherPage.imageUrl(photo?.url);
        if (!url) return '';
        return `<figure class="provider-photo"><img src="${escape(url)}" alt="${escape(photo.caption || caption)}" loading="lazy"><figcaption>${escape(photo.caption || caption)}</figcaption></figure>`;
    }

    /* ---------- DETAILS DIALOG AND MENU ---------- */
    function closeDialog() {
        const dialog = document.querySelector('.provider-dialog');
        dialog?.close(); dialog?.remove();
        if (previousOverflow !== null) document.body.style.overflow = previousOverflow;
        previousOverflow = null;
        if (returnFocus?.isConnected) returnFocus.focus({ preventScroll: true });
    }

    function menuMarkup(provider) {
        const menu = provider.workspace.menu;
        if (!menu) return '';
        return `<div class="provider-menu-tools"><label>Search the menu<input type="search" data-provider-menu-search placeholder="Dish name or ingredient"></label>
            <label>Category<select data-provider-menu-category><option value="">All categories</option>${menu.categories.map(category => `<option value="${escape(category.id)}">${escape(category.name)}</option>`).join('')}</select></label></div>
            <p role="status" aria-live="polite" data-provider-menu-count></p><div class="provider-menu-grid" data-provider-menu-results></div>`;
    }

    function renderMenu() {
        const dialog = document.querySelector('.provider-dialog');
        const result = dialog?.querySelector('[data-provider-menu-results]');
        if (!result || !currentProvider) return;
        const query = dialog.querySelector('[data-provider-menu-search]').value.toLowerCase().trim();
        const category = dialog.querySelector('[data-provider-menu-category]').value;
        const items = (currentProvider.workspace.menu?.items || []).filter(item =>
            item.mod?.status !== 'hidden' && (!category || item.cat === category) &&
            (item.name + ' ' + item.desc).toLowerCase().includes(query));
        dialog.querySelector('[data-provider-menu-count]').textContent = items.length + (items.length === 1 ? ' menu item' : ' menu items');
        result.innerHTML = items.map(item => `<article class="provider-dish">
            ${previewImage({ url: item.url, caption: item.name })}<div><h3>${escape(item.name)}</h3><p>${escape(item.desc)}</p>
            <div class="provider-dish-price"><b>${window.GatherPage.money(item.price)}</b>${item.soldOut ? '<span>Currently sold out</span>' : ''}</div></div></article>`).join('') || '<p>No dishes match. Try another category or search.</p>';
    }

    function openDialog(dialog) {
        document.body.append(dialog);
        previousOverflow = document.body.style.overflow;
        document.body.style.overflow = 'hidden';
        dialog.addEventListener('cancel', event => { event.preventDefault(); closeDialog(); });
        dialog.addEventListener('click', event => {
            if (event.target === dialog || event.target.closest('[data-provider-close]')) closeDialog();
        });
        dialog.showModal();
        dialog.querySelector('[data-provider-close]').focus({ preventScroll: true });
    }

    function canContact(provider) {
        const room = window.GatherPlanContext?.get();
        if (room?.stage !== 'final') return false;
        const winner =
            room.finalPlan?.providerId || room.recommendations?.[room.winner]?.providerId;
        return provider.id === winner || (room.type === 'tourism' && provider.type === 'guide' &&
            providers.guideCovers(provider, room.finalPlan?.name || room.recommendations?.[room.winner]?.name));
    }

    function reservationButton(item, room) {
        const provider = providers.findProvider(item);
        if (
            !provider ||
            provider.destination ||
            !providers.isPublic(provider) ||
            !canContact(provider)
        )
            return '';
        const status = requestStatus(provider.id, room.id);
        const statusMarkup = `<div class="provider-reservation-state" data-provider-status-id="${escape(provider.id)}" data-provider-status-room="${escape(room.id)}" role="status"${status ? '' : ' hidden'}>${status}</div>`;
        const reserveButton = hidden => `<button class="btn" type="button" data-provider-request="${escape(provider.id)}" data-provider-room="${escape(room.id)}"${hidden ? ' hidden' : ''}>Reserve →</button>`;
        return (isManager(room) ? reserveButton(hasLiveRequest(provider, room.id)) : '') + statusMarkup;
    }

    function sessionsMarkup(provider) {
        const room = window.GatherPlanContext?.get();
        const pick = (room?.recommendations || window.GatherPlanContext.options())?.find((item) => item.providerId === provider.id);
        const session = pick?.session;
        return `<div class="provider-session-intro"><span class="provider-eyebrow">Matched to your group</span><h3>${session ? 'A session that fits the plan.' : 'Your group comes first.'}</h3><p>${session ? 'This session is included in the option your group votes on. No separate selection is needed.' : 'Gather checks the group’s dates, hours, budget and available places before suggesting an activity.'}</p></div>
            ${session ? `<article class="provider-session"><div><b>${escape(provider.name)}</b><p>${escape(dayLabel(session.date))} · ${escape(session.time)}</p><span>Room for all ${room.size} people</span></div></article>` : ''}
            <p class="provider-request-note">${room?.stage === 'final' ? 'Your selected plan can now be sent to the provider.' : 'Vote and lock your group’s choice before reserving places.'}</p>`;
    }

    function providerFacts(provider) {
        const profile = provider.workspace.profile;
        if (provider.type === 'guide') return '';
        const rows = provider.type === 'restaurant'
            ? [['Cuisine', profile.cuisine], ['Dietary options', profile.dietary], ['Atmosphere', profile.atmosphere], ['Setting', profile.environment]]
            : provider.type === 'events' ? [['Occasions', provider.workspace.service?.occasions]]
                : [['Activity', profile.category], ['Setting', profile.environment], ['Intensity', profile.intensity]];
        const additionalTags = (profile.tags || []).filter(tag => !rows.some(([, values]) => [].concat(values || []).includes(tag)));
        if (additionalTags.length) rows.push(['Facilities & highlights', additionalTags]);
        const rooftopHours = provider.type === 'restaurant'
            ? (profile.hours || []).filter(day => !day.closed && day.rooftopOpen) : [];
        if (rooftopHours.length) rows.push(['Rooftop opens', rooftopHours.map(day => day.day + ' ' + day.rooftopOpen)]);
        return '<div class="provider-facts">' + rows.map(([label, value]) => {
            const text = Array.isArray(value) ? value.join(' · ') : value;
            return `<div><span>${escape(label)}</span><b>${escape(text || 'Not specified by provider')}</b></div>`;
        }).join('') + '</div>';
    }

    function guideWhatsApp(provider) {
        if (provider.type !== 'guide') return '';
        const number = String(provider.workspace.profile.whatsapp || '').replace(/\D/g, '').replace(/^0(?=7)/, '962');
        return /^\d{9,15}$/.test(number) ? `<a class="provider-open" href="https://wa.me/${number}" target="_blank" rel="noopener">WhatsApp ↗</a>` : '';
    }

    function guidePlaceSummary(place) {
        return `<div><strong>${escape(place.name)}</strong>
            <span>${escape(providers.guideRate(place))}${place.duration ? ' · ' + escape(place.duration) + ' hours' : ''}</span>
            ${place.notes ? `<small>${escape(place.notes)}</small>` : ''}
            ${place.offer ? `<small class="guide-offer-note">${escape(place.offer)}</small>` : ''}</div>`;
    }

    function restaurantOfferNotes(provider) {
        if (provider.type !== 'restaurant') return '';
        const plan = window.GatherPlanContext?.snapshot(provider);
        const offers = providers.groupOffers(provider, plan?.date);
        if (!offers.length) return '';
        return `<details class="provider-group-offers"><summary>${offers.length === 1 ?
            'Group offer · ' + escape(offers[0].title) : offers.length + ' group offers'}</summary>
            ${offers.map(offer => {
                const meal = provider.workspace.menu?.items.find(item => item.id === offer.mealId);
                const deal = offer.kind === 'percent' ? offer.value + '% off ' + (meal?.name || 'the bill') :
                    offer.kind === 'free' ? 'Free ' + offer.value : offer.value + ' JD per person';
                return `<div><strong>${escape(offer.title)}</strong>
                    <p>${escape(deal)}</p>
                    ${offer.desc ? `<p>${escape(offer.desc)}</p>` : ''}
                    <small>Through ${escape(offer.end)}</small></div>`;
            }).join('')}</details>`;
    }

    function showDetails(id, button, roomId) {
        const provider = providers.getProvider(id);
        if (!provider) return;
        closeDialog();
        currentProvider = provider;
        returnFocus = button;
        currentRoomId = roomId || window.GatherPlanContext?.get()?.id || currentRoomId;
        destinationName = provider.destination ? provider.name : button?.dataset.providerPlace || '';
        const dialog = document.createElement('dialog');
        dialog.className = 'provider-dialog';
        dialog.setAttribute('aria-labelledby', 'providerTitle');
        const service = provider.workspace.service;
        const hasSessions = provider.type === 'activity' && !provider.destination && provider.planType !== 'other';
        const tabs = [['photos', 'Photos'], ...(provider.type === 'restaurant' ? [['menu', 'Menu']] : []),
            ...(hasSessions ? [['sessions', 'Suggested session']] : []), ...(provider.destination ? [['guides', 'Local guides']] : []),
            ['about', service ? 'Services' : 'About']];
        const location = provider.type === 'guide' ? provider.city : [provider.workspace.profile.streetAddress, provider.area, provider.city].filter(Boolean).join(' · ');
        dialog.innerHTML = `<header class="provider-dialog-heading"><div><span class="provider-eyebrow">${escape(provider.category || provider.type)}</span><h2 id="providerTitle">${escape(provider.name)}</h2><p>${escape(location)}</p></div>
            <button class="provider-close" type="button" data-provider-close aria-label="Close provider details">×</button></header>
            ${restaurantOfferNotes(provider)}
            <div class="provider-detail-tabs" role="tablist" aria-label="Provider details">${tabs.map(([key, label], index) => `<button type="button" role="tab" id="providerTab-${key}" aria-controls="providerPanel-${key}" aria-selected="${index === 0}" tabindex="${index === 0 ? 0 : -1}" data-provider-detail-tab="${key}">${label}</button>`).join('')}</div>
            <section role="tabpanel" id="providerPanel-photos" aria-labelledby="providerTab-photos" class="provider-gallery">${provider.photos.map(photo => previewImage(photo, provider.name)).join('')}</section>
            ${provider.type === 'restaurant' ? `<section role="tabpanel" id="providerPanel-menu" aria-labelledby="providerTab-menu" hidden>${menuMarkup(provider)}</section>` : ''}
            ${hasSessions ? `<section role="tabpanel" id="providerPanel-sessions" aria-labelledby="providerTab-sessions" hidden>${sessionsMarkup(provider)}</section>` : ''}
            ${provider.destination ? `<section role="tabpanel" id="providerPanel-guides" aria-labelledby="providerTab-guides" hidden><h3>See ${escape(provider.name)} through local eyes</h3>${serviceCards('guide', currentRoomId, provider.name)}</section>` : ''}
            <section role="tabpanel" id="providerPanel-about" aria-labelledby="providerTab-about" hidden>
            ${providerFacts(provider)}<p class="provider-story">${escape(service?.scope || provider.description)}</p>
            ${service ? `<div class="provider-facts"><div><span>Group pricing</span><b>${escape(provider.type === 'guide' ? 'See prices for each listed place' : service.pricing)}</b></div><div><span>Explore with us</span><b>${escape(provider.type === 'guide' ? providers.guidePlaces(provider).map(entry => entry.name).join(' · ') : service.area)}</b></div>${provider.type === 'guide' ? '<div><span>Languages</span><b>' + escape((provider.workspace.profile.languages || []).join(' · ')) + '</b></div>' : ''}</div>` : `<p>${escape(provider.workspace.profile.price || '')}</p>`}
            ${provider.type === 'guide' ? `<div class="guide-place-list">${providers.guidePlaces(provider).map(guidePlaceSummary).join('')}</div>` : ''}
            <p>Contact: ${escape(provider.workspace.profile.phone)} · ${escape(provider.email)}</p>${guideWhatsApp(provider)}</section>
            <footer class="provider-dialog-footer">${canContact(provider) ? reservationButton(provider, window.GatherPlanContext.get()) : '<span>Browse the details now. Your group votes and locks a choice before contacting a provider.</span>'}<button class="provider-open" type="button" data-provider-close>Close</button></footer>`;
        openDialog(dialog);
        renderMenu();
    }

    function selectDetailTab(button) {
        const dialog = button.closest('dialog');
        for (const tab of dialog.querySelectorAll('[role="tab"]')) {
            tab.setAttribute('aria-selected', tab === button ? 'true' : 'false');
            tab.tabIndex = tab === button ? 0 : -1;
        }
        for (const panel of dialog.querySelectorAll('[role="tabpanel"]')) panel.hidden = panel.id !== button.getAttribute('aria-controls');
        const footer = dialog.querySelector('.provider-dialog-footer');
        if (footer) footer.hidden = ['guides', 'sessions'].includes(button.dataset.providerDetailTab);
    }

    /* ---------- OPTIONAL GUIDES AND EVENT PLANNERS ---------- */
    function serviceType(room, preference = {}) {
        if (room.type === 'tourism') return 'guide';
        if (room.type === 'other' && room.recommendations?.some(item => item.offer)) return '';
        const submitted = Object.values(room.preferences || {}).flatMap(preference =>
            [...(preference.selections?.occasion || []), ...(preference.selections?.vibe || [])]);
        const occasion = [...(preference.sel?.occasion || []), ...(preference.sel?.vibe || []), ...submitted, room.name || '', room.note || ''].join(' ');
        if (room.type === 'other' && /birthday|graduation|celebrat|party|planning|decorations/i.test(occasion)) return 'events';
        return '';
    }

    function serviceCards(type, roomId, place = '') {
        const room = window.GatherPlanContext?.get();
        const chosenPlace = place || (room?.type === 'tourism' && room.stage === 'final' ?
            room.finalPlan?.name || room.recommendations?.[room.winner]?.name : '') || guidePlaceFilter;
        const all = providers.available(type);
        const matches = all.filter(provider => type !== 'guide' ||
            (!chosenPlace || providers.guideCovers(provider, chosenPlace)) &&
            (!guideLanguageFilter || provider.workspace.profile.languages?.includes(guideLanguageFilter)));
        const places = [...new Set(all.flatMap(provider => providers.guidePlaces(provider).map(entry => entry.name)))].sort();
        const languages = [...new Set(all.flatMap(provider => provider.workspace.profile.languages || []))].sort();
        const filters = type === 'guide' ? `<div class="guide-filters">${chosenPlace && (place || room?.stage === 'final') ?
            '<span class="chip sm lil">Guides for ' + escape(chosenPlace) + '</span>' :
            '<label>Place<select data-guide-place><option value="">All listed places</option>' + places.map(name => '<option ' + (name === guidePlaceFilter ? 'selected' : '') + '>' + escape(name) + '</option>').join('') + '</select></label>'}
            <label>Language<select data-guide-language><option value="">Any language</option>${languages.map(name => '<option ' + (name === guideLanguageFilter ? 'selected' : '') + '>' + escape(name) + '</option>').join('')}</select></label></div>` : '';
        return `<div data-guide-list data-room="${escape(roomId || '')}" data-place="${escape(place)}">${filters}<p class="provider-service-intro">${type === 'guide' ? 'Compare guides by destination, language, and rate.' : 'You bring the people. Find someone to bring the occasion together.'} Send your plan for a personal quote.</p>
            <div class="provider-service-grid">${matches.map((provider, index) => `<article class="provider-service-card">
            <div class="provider-service-cover">${previewImage(provider.photos[0], provider.name)}<span class="provider-service-badge">${type === 'guide' ? 'Local guide' : 'Event planner'}</span></div>
            <div><span class="provider-eyebrow">${type === 'guide' ? `${provider.workspace.profile.experience || 5} years exploring together` : ['Thoughtful details', 'Big moments, beautifully planned', 'Your people. Your style.'][index % 3]}</span>
            <h3>${escape(provider.name)}</h3><p>${escape(provider.workspace.service?.scope)}</p>
            ${type === 'guide' ? '<div class="guide-place-list">' + providers.guidePlaces(provider)
                .filter(entry => !chosenPlace || entry.name.toLocaleLowerCase() === chosenPlace.toLocaleLowerCase()).map(guidePlaceSummary).join('') +
                '</div><p class="guide-languages">' + escape((provider.workspace.profile.languages || []).join(' · ')) + '</p>' + guideWhatsApp(provider) : providerFacts(provider)}
            ${type === 'guide' ? '' : `<div class="provider-price">${escape(provider.workspace.service?.pricing)}</div>`}
            <span class="provider-availability"><i></i>Accepting group requests</span>
            <button class="provider-open" type="button" data-provider-open="${escape(provider.id)}" data-provider-room="${escape(roomId || '')}" data-provider-place="${escape(place)}">Meet your ${type === 'guide' ? 'guide' : 'planner'} ↗</button>
            ${type === 'guide' && canContact(provider) && isManager(room) ? `<button type="button" class="btn s" data-provider-request="${escape(provider.id)}" data-provider-room="${escape(roomId || '')}" data-provider-place="${escape(place)}"${hasLiveRequest(provider, roomId) ? ' hidden' : ''}>Share our trip →</button>` : ''}
            <div class="provider-request-status" data-provider-status-id="${escape(provider.id)}" data-provider-status-room="${escape(roomId || '')}" role="status">${requestStatus(provider.id, roomId)}</div></div></article>`).join('') || '<p>No guides list this place and language yet. Try another language or continue without a guide.</p>'}</div></div>`;
    }

    function isManager(room) {
        return room?.members?.some(member => member.id === 'me' && member.host && member.joined);
    }

    function roomRequestsUrl(roomId) {
        return '/api/rooms/' + encodeURIComponent(roomId) + '/requests';
    }

    function requestFor(provider, roomId) {
        if (!provider || !roomId) return;
        if (String(roomId) === reservationRoomId) return reservationStatuses.get(provider.id);
    }

    function statusCode(request) {
        return request?.status.toLowerCase().replace(' ', '_');
    }

    function hasLiveRequest(provider, roomId) {
        const status = statusCode(requestFor(provider, roomId));
        return Boolean(status && status !== 'declined');
    }

    function requestStatus(id, roomId) {
        const provider = providers.getProvider(id);
        const request = requestFor(provider, roomId);
        if (!request) return '';
        const status = statusCode(request);
        const reply = request.latestReply;
        const title = {
            confirmed: provider.type === 'guide' ? '✓ Guide confirmed' : `✓ Reserved · ${request.size} seats confirmed`,
            declined: request.withdrawn ? 'Request withdrawn' : 'Request declined',
            new: 'Request sent · Awaiting reply',
            in_progress: 'Request sent · In progress'
        }[status];
        const next = {
            confirmed: 'Your reservation is confirmed with the provider.',
            declined: `${request.withdrawn ? 'The room manager took it back.' : escape(provider.name) + ' can’t take this one.'} The room manager can send a new request.`
        }[status] || 'Waiting for provider confirmation.';
        const message = status === 'declined'
            ? `<p>${next}</p>${reply ? `<p>Last message from ${escape(provider.name)}: ${escape(reply)}</p>` : ''}`
            : `<p>${reply ? 'Provider reply: ' + escape(reply) : next}</p>`;
        const withdraw = request.canWithdraw
            ? `<button type="button" class="btn s w mt8" data-provider-withdraw="${escape(request.id)}" data-provider-name="${escape(provider.name)}">Withdraw request</button>` : '';
        return `<p class="reservation-status-title"><b>${title}</b></p>${message}${withdraw}`;
    }

    // Only a pending request can be withdrawn; a confirmed one is between the group and the provider.
    function confirmWithdraw(button) {
        const { providerWithdraw: requestId, providerName: name } = button.dataset;
        const roomId = reservationRoomId;
        closeDialog();
        returnFocus = button;
        const dialog = document.createElement('dialog');
        dialog.className = 'provider-dialog provider-request-dialog';
        dialog.setAttribute('aria-labelledby', 'providerWithdrawTitle');
        dialog.innerHTML = `<header class="provider-dialog-heading"><div><span class="provider-eyebrow">Group reservation</span><h2 id="providerWithdrawTitle">Withdraw this request?</h2></div><button class="provider-close" type="button" data-provider-close aria-label="Close">×</button></header>
            <div class="provider-plan-brief"><p>${escape(name)} will see that your group no longer needs this reservation. Your plan stays locked, and you can send a new request.</p>
            <p data-provider-withdraw-error role="alert"></p>
            <div class="row g8 w mt16"><button class="btn" type="button" data-provider-withdraw-yes>Withdraw request</button><button class="btn s w" type="button" data-provider-close>Keep it</button></div></div>`;
        const confirm = dialog.querySelector('[data-provider-withdraw-yes]');
        confirm.addEventListener('click', async () => {
            confirm.disabled = true;
            try {
                await gatherPost(`${roomRequestsUrl(roomId)}/${encodeURIComponent(requestId)}/withdraw`);
                closeDialog();
            } catch (error) {
                dialog.querySelector('[data-provider-withdraw-error]').textContent = error.message;
            }
            // Also after an error: the provider may have answered in the meantime.
            await refreshRequestStatuses();
        });
        openDialog(dialog);
    }

    async function refreshRequestStatuses(room = window.GatherPlanContext?.get()) {
        const roomId = String(room?.id ?? '');
        if (room?.stage === 'final' && room.type !== 'other' && /^\d+$/.test(roomId)) {
            const fetchId = ++statusFetch;
            try {
                const response = await fetch(roomRequestsUrl(roomId), {
                    headers: { Accept: 'application/json', 'X-Requested-With': 'XMLHttpRequest' }
                });
                if (!response.ok) return;
                const requests = await response.json();
                if (fetchId !== statusFetch) return;
                reservationRoomId = roomId;
                reservationStatuses = new Map();
                // The API returns newest first; choose the current row after a decline and resend.
                for (const request of requests) {
                    if (!reservationStatuses.has(request.partnerId)) reservationStatuses.set(request.partnerId, request);
                }
            } catch (error) {
                console.error('Could not refresh reservations.', error);
                return;
            }
        }

        for (const button of document.querySelectorAll('[data-provider-request]')) {
            const provider = providers.getProvider(button.dataset.providerRequest);
            const request = requestFor(provider, button.dataset.providerRoom);
            if (provider?.type !== 'events') {
                button.hidden = hasLiveRequest(provider, button.dataset.providerRoom);
                continue;
            }
            if (request && request.status !== 'Declined') {
                const existingStatus = [...button.parentElement.querySelectorAll('[data-provider-status-id]')].find(status =>
                    status.dataset.providerStatusId === button.dataset.providerRequest && status.dataset.providerStatusRoom === button.dataset.providerRoom);
                if (existingStatus) { button.remove(); continue; }
                const status = document.createElement('div');
                status.className = 'provider-reservation-state';
                status.dataset.providerStatusId = button.dataset.providerRequest;
                status.dataset.providerStatusRoom = button.dataset.providerRoom;
                status.setAttribute('role', 'status');
                button.replaceWith(status);
            }
        }
        for (const status of document.querySelectorAll('[data-provider-status-id]')) {
            status.innerHTML = requestStatus(status.dataset.providerStatusId, status.dataset.providerStatusRoom);
            if (providers.getProvider(status.dataset.providerStatusId)?.type !== 'events') status.hidden = !status.innerHTML;
        }
        showChosenGuide();
    }

    // Once the group has asked a guide, the final plan names that guide instead of inviting them to compare guides.
    function showChosenGuide() {
        const summary = document.querySelector('.provider-plan-services summary');
        if (!summary) return;
        const asked = [...reservationStatuses.entries()]
            .map(([id, request]) => ({ guide: providers.getProvider(id), status: statusCode(request) }))
            .filter(entry => entry.guide?.type === 'guide' && entry.status !== 'declined');
        const chosen = asked.find(entry => entry.status === 'confirmed') || asked[0];
        if (!chosen) return;
        const confirmed = chosen.status === 'confirmed';
        summary.querySelector('b').textContent = confirmed ? 'Your guide is ' + chosen.guide.name + '.' : 'You asked ' + chosen.guide.name + ' to guide you.';
        summary.querySelector('em').textContent = confirmed ? 'Guide confirmed. Their replies are in Offers & replies.' : 'Waiting for their answer. You will get a notification.';
    }

    function preferenceTabs(room, preference, content, primaryLabel = 'Your preferences') {
        const type = serviceType(room, preference);
        if (!type) return content;
        const label = type === 'guide' ? 'Tour guides' : 'Event planners';
        return `<div class="provider-context-tabs" role="tablist" aria-label="Planning options">
            <button type="button" role="tab" id="planningPreferencesTab" aria-controls="planningPreferences" aria-selected="true" data-provider-planning-tab="planningPreferences">${escape(primaryLabel)}</button>
            <button type="button" role="tab" id="planningServicesTab" aria-controls="planningServices" aria-selected="false" tabindex="-1" data-provider-planning-tab="planningServices">${label} <span>${providers.available(type).length}</span></button></div>
            <section id="planningPreferences" role="tabpanel" aria-labelledby="planningPreferencesTab">${content}</section>
            <section id="planningServices" role="tabpanel" aria-labelledby="planningServicesTab" hidden><h2>${label} for your group</h2>${serviceCards(type, room.id)}</section>`;
    }

    function planServices(room) {
        const type = serviceType(room);
        if (!type) return '';
        return `<section class="provider-plan-services"><details><summary><span class="provider-service-symbol" aria-hidden="true">${type === 'guide' ? '✦' : '★'}</span><span><small>THE PLAN IS YOURS. THE DETAILS CAN BE SHARED.</small><b>${type === 'guide' ? 'Good places. Even better with a local.' : 'Make the moment feel like you.'}</b><em>${type === 'guide' ? 'Compare local guides for your trip' : 'Find a planner for your celebration'} · ${providers.available(type).length} to meet</em></span><span class="provider-summary-action">${type === 'guide' ? 'Explore guides' : 'Meet planners'} ↓</span></summary><div class="provider-services-expanded">${serviceCards(type, room.id)}</div></details></section>`;
    }

    function serviceDiscoveryButton(room) {
        const type = serviceType(room);
        if (!type) return '';
        return `<button class="provider-open provider-hero-service" type="button" data-provider-services>${type === 'guide' ? 'Explore local guides' : 'Meet event planners'} · ${providers.available(type).length} →</button>`;
    }

    // "Thu, 31 Dec 2026 · 7:00 PM"
    function whenText(date, time) {
        const day = new Date(date + 'T12:00:00Z');
        const dayText = Number.isFinite(day.getTime())
            ? new Intl.DateTimeFormat('en-GB', {weekday:'short', day:'numeric', month:'short', year:'numeric', timeZone:'UTC'}).format(day) : 'Date to agree';
        const [hour, minute] = String(time || '').split(':').map(Number);
        return Number.isInteger(hour) && Number.isInteger(minute)
            ? dayText + ' · ' + (hour % 12 || 12) + ':' + String(minute).padStart(2, '0') + (hour < 12 ? ' AM' : ' PM') : dayText;
    }

    function showRequest(id, button, roomId) {
        const provider = providers.getProvider(id);
        if (!providers.isPublic(provider) || !canContact(provider)) return;
        const room = window.GatherPlanContext.get();
        if (!isManager(room)) return;
        const session = room.recommendations?.[room.winner]?.session || null;
        const selectedPlace = provider.type === 'guide' ? button?.dataset.providerPlace || destinationName || '' : '';
        requestPlan = window.GatherPlanContext?.snapshot(provider, session, selectedPlace);
        if (requestPlan && provider.type === 'guide') {
            requestPlan.language = guideLanguageFilter;
            requestPlan.languageId = provider.workspace.profile.languageIds?.[guideLanguageFilter] ?? null;
            const place = String(requestPlan.place || '').trim().toLocaleLowerCase();
            requestPlan.guidedPlace = providers.guidePlaces(provider).find(entry => entry.name.trim().toLocaleLowerCase() === place);
        }
        // Restaurants and guides are asked for the locked day and time only; an activity is asked for its session.
        const usesLockedTime = provider.type === 'restaurant' || provider.type === 'guide';
        const locked = usesLockedTime ? window.GatherPlanContext.lockedWhen() : null;
        if (requestPlan && locked) Object.assign(requestPlan, locked);
        const rememberedFocus = returnFocus;
        closeDialog();
        returnFocus = button?.isConnected ? button : rememberedFocus;
        currentRoomId = requestPlan?.roomId || roomId || currentRoomId;
        const dialog = document.createElement('dialog');
        dialog.className = 'provider-dialog provider-request-dialog';
        dialog.setAttribute('aria-labelledby', 'providerRequestTitle');
        const plan = requestPlan;
        dialog.innerHTML = `<header class="provider-dialog-heading"><div><span class="provider-eyebrow">${provider.type === 'guide' ? 'Your trip, with local insight' : 'Group reservation'}</span><h2 id="providerRequestTitle">${escape(provider.name)}</h2></div><button class="provider-close" type="button" data-provider-close aria-label="Close request">×</button></header>
            ${plan && usesLockedTime && !locked ? `<div class="provider-plan-brief"><h3>Lock your plan first</h3><p>A reservation uses the date and time of your locked plan. Lock the plan, then ask again.</p><a class="btn" href="/pages/room/room.html?room=${encodeURIComponent(plan.roomId)}">Open the room →</a></div>` :
            !plan ? `<div class="provider-plan-brief"><h3>Start with your group’s plan</h3><p>Create a Gather or open your room first. Your date, group size and preferences will travel with your request.</p><a class="btn" href="/pages/create/create.html?type=${provider.type === 'guide' ? 'tourism' : provider.type === 'events' || provider.planType === 'other' ? 'other' : provider.type}">Plan it with friends →</a></div>` : `
            <form data-provider-request-form="${escape(id)}">
            <div class="provider-plan-brief"><span class="provider-eyebrow">Your reservation details</span><h3>${escape(plan.name)}</h3>
                <dl><div><dt>${provider.type === 'guide' ? 'Route / destination' : 'Place'}</dt><dd>${escape(plan.place)}</dd></div><div><dt>When</dt><dd data-request-when>${escape(whenText(plan.date, plan.time))}</dd></div><div><dt>Your group</dt><dd>${plan.size} ${plan.size === 1 ? 'person' : 'people'} · ${escape(plan.occasion)}</dd></div></dl>
                ${usesLockedTime ? '<p class="provider-session-difference">The date and time come from your locked plan and can’t be changed here.</p>' : ''}
                ${session && (plan.originalDate !== plan.date || plan.originalTime !== plan.time) ? `<p class="provider-session-difference">This session is on ${escape(whenText(plan.date, plan.time))}. Your plan is ${escape(whenText(plan.originalDate, plan.originalTime))}. Sending requests this session; it does not change your group’s plan.</p>` : ''}
            </div>
            <input type="hidden" name="name" value="${escape(plan.contactName)}"><input type="hidden" name="occasion" value="${escape(plan.occasion)}">
            ${plan.guidedPlace ? `<p class="provider-request-note">${escape(providers.guideRate(plan.guidedPlace))}${plan.guidedPlace.offer ? ' · ' + escape(plan.guidedPlace.offer) : ''}</p>` : ''}
            <input type="hidden" name="size" value="${plan.size}">
            <div class="provider-request-fields"><label class="provider-wide-field">Anything the provider should know? <small>Optional</small><textarea name="note" rows="3" maxlength="2000" placeholder="Accessibility, setup, arrival details…"></textarea></label></div>
            <p class="provider-request-note">${escape(plan.contactName)} is sending this plan to the provider’s inbox. They will confirm availability and a quote. A request is not a confirmed booking; no payment is taken.</p>
            <p data-provider-request-error role="alert"></p><button class="btn" type="submit">${provider.type === 'guide' ? 'Send guide request' : 'Reserve'} →</button></form>`}`;
        openDialog(dialog);
    }

    function eventOfferPhoto(photo, providerName) {
        if (photo.url) return previewImage(photo, providerName);
        const [from, to] = Object.hasOwn(HUB_ART_PALETTES, photo.palette) ? HUB_ART_PALETTES[photo.palette] : HUB_ART_PALETTES.ocean;
        const scene = Object.hasOwn(ART, photo.kind) ? ART[photo.kind] : ART.friends;
        return `<figure class="provider-photo"><div class="ph" style="--g1:${from};--g2:${to};min-height:170px">
            <div class="art"><svg viewBox="0 0 400 300" preserveAspectRatio="xMidYMid slice" aria-hidden="true">${scene}</svg></div>
            </div><figcaption>${escape(photo.caption || providerName)}</figcaption></figure>`;
    }

    // "2026-12-31" -> "Thu 31 Dec 2026"; anything else is shown as it came.
    function eventDay(value) {
        const day = /^\d{4}-\d{2}-\d{2}$/.test(value || '') ? new Date(value + 'T12:00:00') : null;
        return day ? day.toLocaleDateString('en-GB', { weekday: 'short', day: 'numeric', month: 'short', year: 'numeric' }) : String(value || '');
    }
    const plural = (count, word) => `${count} ${word}${count === 1 ? '' : 's'}`;
    function eventOffersView(room, data, open = null) {
        const id = encodeURIComponent(room.id);
        const messages = '/pages/messages/messages.html?room=' + id;
        const offers = data.offers;
        return `<div class="page wrap event-offers-page"><a class="chip" href="/pages/room/room.html?room=${id}">← ${escape(room.name)}</a>
            <h1 class="mt24" style="font-size:clamp(2rem,4vw,3.4rem)">${offers.length ? 'Your event offers' : data.sent ? 'Your request is out.' : 'Share your event brief'}</h1>
            <p class="mut mt16">${escape(data.occasion)} · ${escape(eventDay(data.date))} · ${plural(data.guests, 'guest')} · ${data.budget} JD total budget</p>
            <div class="event-offer-progress mt24"><span>${plural(offers.length, 'offer')} received · sent to ${plural(data.sent, 'event manager')}</span><button class="provider-open" type="button" data-offer-action="refresh">Check for offers ↻</button></div>
            <p class="sm mut mt16" role="alert" data-offer-error></p>
            ${data.canSend ? '<button class="btn mt16" type="button" data-offer-action="brief">Send event brief →</button>' : ''}
            ${offers.length ? '<div class="event-offer-grid mt32">' + offers.map(offer => `<article class="card event-offer-card">
                <span class="chip sm lil">${offer.total <= data.budget ? 'Within budget' : 'Above budget'}</span>
                <h2>${escape(offer.partnerName)}</h2><p class="event-offer-price">${offer.total} <span>JD total</span></p>
                <p>Available for ${escape(eventDay(offer.date))}</p>${offer.canRequestChanges || !data.canRequestChanges ? '' : '<p class="sm mut">This offer can no longer be changed or accepted.</p>'}
                <a class="provider-open" href="#offer-${offer.requestId}">Photos & details ↗</a></article>`).join('') + '</div>'
                : data.sent ? '<div class="card mt32"><h2>Waiting for event managers</h2><p class="mut mt16">Each manager can review your event and send an offer.</p></div>' : ''}
            ${offers.map(offer => `<details class="card mt32" id="offer-${offer.requestId}"${open === offer.requestId ? ' open' : ''}>
                <summary>${escape(offer.partnerName)} · Version ${offer.version}</summary>
                <div class="provider-gallery mt16">${offer.photos.map(photo => eventOfferPhoto(photo, offer.partnerName)).join('')}</div>
                <ul class="mt16">${offer.lines.map(line => `<li>${escape(line.label)} × ${line.quantity} · ${window.GatherPage.money(line.lineTotal)}${line.note ? ' · ' + escape(line.note) : ''}
                    ${offer.canRequestChanges && line.kind === 'feature' ? `<button class="provider-open" type="button" data-offer-action="remove" data-request="${offer.requestId}" data-item="${line.id}">Ask to remove</button>` : ''}</li>`).join('')}</ul>
                ${offer.canAccept ? `<button class="btn s mt16" type="button" data-offer-action="accept" data-request="${offer.requestId}" data-version="${offer.version}">Accept version ${offer.version} · ${offer.total} JD →</button>` : ''}
                ${offer.canRequestChanges && offer.features.length ? `<label class="field mt16"><span>Optional extra</span>
                    <select class="in" data-offer-feature>${offer.features.map(feature => `<option value="${feature.id}">${escape(feature.name)} · ${window.GatherPage.money(feature.price)}</option>`).join('')}</select></label>
                    <button class="btn s mt16" type="button" data-offer-action="add" data-request="${offer.requestId}">Ask to add</button>` : ''}
                <p class="sm mt16" data-offer-feedback role="status"></p></details>`).join('')}
            ${['final','done'].includes(room.stage) ? `<a class="btn mt24" href="/pages/final/final.html?room=${id}">Open final plan →</a>` : ''}
            <a class="provider-open mt24" href="${messages}">Offers & replies →</a></div>`;
    }

    async function loadEventOffers(room, content) {
        const url = '/api/rooms/' + encodeURIComponent(room.id);
        async function render(open = Number(location.hash.replace('#offer-', ''))) {
            const response = await fetch(url + '/offers', { headers: { Accept: 'application/json', 'X-Requested-With': 'XMLHttpRequest' } });
            if (!response.ok) throw new Error('Could not load event offers. Please try again.');
            content.innerHTML = eventOffersView(room, await response.json(), open);
        }
        // The offer changed since the manager read it (HTTP 409): show the latest version, open, and ask for a new review.
        async function reviewAgain(requestId, message) {
            await render(requestId);
            const section = document.getElementById('offer-' + requestId);
            const feedback = section?.querySelector('[data-offer-feedback]') || content.querySelector('[data-offer-error]');
            if (feedback) {
                feedback.setAttribute('role', 'alert');
                feedback.textContent = (message || 'The offer changed.') + ' This is the latest version. Check it before accepting.';
            }
            section?.scrollIntoView({ block: 'start' });
        }

        await render();
        content.addEventListener('click', async event => {
            const link = event.target.closest('a[href^="#offer-"]');
            if (link) document.getElementById(link.hash.slice(1)).open = true;
            const button = event.target.closest('[data-offer-action]');
            if (!button || button.disabled) return;
            const action = button.dataset.offerAction;
            const section = button.closest('details');
            const feedback = section?.querySelector('[data-offer-feedback]') || content.querySelector('[data-offer-error]');
            button.disabled = true;
            feedback.textContent = '';
            try {
                if (action === 'accept') {
                    // Send the version the manager reviewed; the server refuses (409) if a newer one exists.
                    try {
                        await gatherPost(url + '/offers/' + button.dataset.request + '/accept?version=' + encodeURIComponent(button.dataset.version));
                    } catch (error) {
                        if (error.status === 409) { await reviewAgain(Number(button.dataset.request), error.message); return; }
                        throw error;
                    }
                    location.assign('/pages/final/final.html?room=' + encodeURIComponent(room.id));
                    return;
                }
                if (action === 'brief') await gatherPost(url + '/brief');
                if (action === 'remove' || action === 'add') {
                    await gatherPost(url + '/offers/' + button.dataset.request + '/change', action === 'add'
                        ? { addFeatureId: Number(section.querySelector('[data-offer-feature]').value) }
                        : { removeItemId: Number(button.dataset.item) });
                    feedback.textContent = 'Change requested. The organizer can send a new version.';
                } else await render();
            } catch (error) { feedback.textContent = error.message; }
            finally { button.disabled = false; }
        });
    }


    // Fewer than three saved options (1 or 2 is a valid result). Submitted answers are locked (D9), so no edit link.
    function matchingFallback(room, items, message = '') {
        const manager = room.members?.some(member => member.id === 'me' && member.host);
        const canOpenVote = manager && items.length && room.stage === 'recs';
        const roomUrl = '/pages/room/room.html?room=' + encodeURIComponent(room.id);
        const lead = message || (items.length
            ? 'Available options, ranked by how closely they match your group.'
            : 'No saved option fits the group right now.');
        const next = canOpenVote ? '<button class="btn" data-act="openvote">Start voting →</button>'
            : items.length && room.stage === 'recs' ? '<p class="sm mut">The room manager will open voting.</p>' : '';
        return `<div class="page wrap"><a class="chip" href="${roomUrl}">← ${escape(room.name)}</a><h1 class="mt24" style="font-size:clamp(3rem,7vw,6rem)">${items.length ? 'Options that fit.' : 'Nothing fits right now.'}</h1><p class="mut mt16">${escape(lead)}</p><div class="grid g2 mt32">${items.map(item=>`<article class="vcard"><div class="bd"><h3>${escape(item.name)}</h3><p class="sm mut mt16">${escape(item.area)} · ${escape(item.price)}</p><p class="chip sm mint mt16">${item.session ? escape(dayLabel(item.session.date)) + ' · ' + escape(item.session.time || '') : escape(item.hours || '')}</p>${window.GatherPage.unavailable(item)}${window.GatherOptionFacts.priceNote(item)}${detailsButton(item)}</div></article>`).join('')}</div><div class="row g16 w mt32"><a class="btn w" href="${roomUrl}">Back to room</a>${next}</div></div>`;
    }

    /* ---------- EVENTS ---------- */
    document.addEventListener('click', event => {
        const discover = event.target.closest('[data-provider-services]');
        if (discover) {
            const section = document.querySelector('.provider-plan-services');
            section.querySelector('details').open = true;
            section.scrollIntoView({ behavior: matchMedia('(prefers-reduced-motion: reduce)').matches ? 'instant' : 'smooth', block: 'start' });
        }
        const plan = event.target.closest('[data-provider-plan]');
        if (plan) {
            event.preventDefault();
            const provider = providers.getProvider(plan.dataset.providerPlan);
            const type = provider.destination ? 'tourism' : provider.planType || provider.type;
            const url = new URL('/pages/create/create.html?type=' + encodeURIComponent(type), location.href);
            if (window.GatherMotion) GatherMotion.navigate(url.href);
            else location.href = url.href;
        }
        const open = event.target.closest('[data-provider-open]');
        if (open) { event.preventDefault(); showDetails(open.dataset.providerOpen, open, open.dataset.providerRoom); }
        const switchTab = event.target.closest('[data-provider-switch]');
        if (switchTab) {
            const target = switchTab.closest('dialog').querySelector('[data-provider-detail-tab=' + switchTab.dataset.providerSwitch + ']');
            target.click(); target.focus({ preventScroll: true });
            target.closest('dialog').scrollTo({ top: 0, behavior: 'smooth' });
        }
        const tab = event.target.closest('[data-provider-detail-tab]');
        if (tab) selectDetailTab(tab);
        const planningTab = event.target.closest('[data-provider-planning-tab]');
        if (planningTab) {
            for (const other of document.querySelectorAll('[data-provider-planning-tab]')) {
                other.setAttribute('aria-selected', String(other === planningTab)); other.tabIndex = other === planningTab ? 0 : -1;
                document.getElementById(other.dataset.providerPlanningTab).hidden = other !== planningTab;
            }
        }
        const withdraw = event.target.closest('[data-provider-withdraw]');
        if (withdraw) confirmWithdraw(withdraw);
        const request = event.target.closest('[data-provider-request]');
        if (request) showRequest(request.dataset.providerRequest, request, request.dataset.providerRoom);
    });
    document.addEventListener('keydown', event => {
        if (event.key === 'Escape' && document.querySelector('.provider-dialog[open]')) {
            event.preventDefault(); closeDialog(); return;
        }
        if (event.target.matches('.ph[data-provider-open]') && ['Enter',' '].includes(event.key)) {
            event.preventDefault(); event.target.click(); return;
        }
        const tab = event.target.closest('[role="tab"]');
        if (!tab || !tab.closest('.provider-detail-tabs,.provider-context-tabs') || !['ArrowLeft','ArrowRight','Home','End'].includes(event.key)) return;
        event.preventDefault();
        const tabs = [...tab.parentElement.querySelectorAll('[role="tab"]')];
        const next = event.key === 'Home' ? 0 : event.key === 'End' ? tabs.length - 1 : (tabs.indexOf(tab) + (event.key === 'ArrowRight' ? 1 : -1) + tabs.length) % tabs.length;
        tabs[next].click(); tabs[next].focus();
    });
    document.addEventListener('change', event => {
        if (!event.target.matches('[data-guide-place],[data-guide-language]')) return;
        if (event.target.matches('[data-guide-place]')) guidePlaceFilter = event.target.value;
        else guideLanguageFilter = event.target.value;
        const container = event.target.closest('[data-guide-list]');
        const holder = document.createElement('div');
        holder.innerHTML = serviceCards('guide', container.dataset.room, container.dataset.place);
        container.replaceWith(holder.firstElementChild);
    });
    document.addEventListener('input', event => { if (event.target.matches('[data-provider-menu-search]')) renderMenu(); });
    document.addEventListener('change', event => { if (event.target.matches('[data-provider-menu-category]')) renderMenu(); });
    document.addEventListener('submit', async event => {
        const form = event.target.closest('[data-provider-request-form]');
        if (!form) return;
        event.preventDefault();
        const submit = form.querySelector('[type="submit"]');
        if (!submit || submit.disabled || !form.reportValidity()) return;
        const errorField = form.querySelector('[data-provider-request-error]');
        const provider = providers.getProvider(form.dataset.providerRequestForm);
        const roomId = currentRoomId;
        const values = Object.fromEntries(new FormData(form));
        const plan = requestPlan;
        submit.disabled = true;
        errorField.textContent = '';
        try {
            await gatherPost(roomRequestsUrl(roomId), {
                partnerId: Number(provider.id.replace(/^partner-/, '')),
                date: plan.date, time: plan.time?.length === 5 ? plan.time + ':00' : plan.time,
                groupSize: Number(values.size), note: values.note,
                sessionId: plan.sessionId ? Number(String(plan.sessionId).replace(/^session-/, '')) : null,
                guidePlaceId: plan.guidedPlace?.id ?? null, languageId: plan.languageId ?? null
            });
            await refreshRequestStatuses();
            if (!form.isConnected) return;
            form.innerHTML = `<div class="provider-request-success" role="status"><span>✓</span><h3>Reservation sent</h3><p>Your plan is in ${escape(provider.name)}’s inbox.</p><p><a class="btn w" href="/pages/messages/messages.html?room=${encodeURIComponent(roomId)}">Open plan conversation →</a></p><button class="btn" type="button" data-provider-close>Done</button></div>`;
            form.querySelector('button').focus();
        } catch (error) {
            errorField.textContent = error.message;
            // Someone else may have sent a request already: show its status behind the dialog.
            if (error.status === 409) await refreshRequestStatuses();
        } finally {
            submit.disabled = false;
        }
    });
    window.addEventListener('focus', () => refreshRequestStatuses());
    const publicCardTemplates = new WeakMap();

    function discoveryCategory(provider) {
        if (provider.type === 'restaurant') return 'Food';
        if (provider.type === 'events' || provider.type === 'guide') return 'Meet';
        const tags = [provider.category, ...(provider.tags || [])].join(' ');
        if (/museum|cultur|heritage|histor|archaeolog|gallery/i.test(tags)) return 'Culture';
        if (provider.destination || /outdoor|hiking|cycling|nature/i.test(tags)) return 'Outdoors';
        return 'Activities';
    }

    function populatePublicCards(rail) {
        let template = publicCardTemplates.get(rail);
        if (!template) {
            template = rail.querySelector('.disc')?.cloneNode(true);
            if (!template) return;
            publicCardTemplates.set(rail, template);
        }
        const filter = rail.dataset.liveDiscovery;
        const town = document.body.dataset.page === 'town';
        const townSections = {local_favorites:'Food', things_to_do:'Activities', cultural_spots:'Culture', meeting_places:'Meet'};
        const list = providers.all().filter(provider => {
            if (town && townSections[provider.townSection]) return filter === townSections[provider.townSection];
            const category = discoveryCategory(provider);
            return filter === 'All' || category === filter || (town && filter === 'Activities' && category === 'Outdoors');
        });
        const cards = list.map((provider, index) => {
            const card = template.cloneNode(true);
            card.style.setProperty('--i', index % 4);
            card.dataset.liveProvider = provider.id;
            card.querySelector('h4').textContent = provider.name;
            const area = card.querySelector('.bd .row .mut');
            if (area) {
                for (const child of [...area.childNodes]) if (child.nodeType === Node.TEXT_NODE) child.remove();
                area.append(' ' + (provider.area || provider.city || ''));
            }
            const price = card.querySelector('.bd .row b');
            if (price) price.textContent = provider.workspace.profile.price || '';
            const [category, duration] = card.querySelectorAll('.ph > .chip');
            if (category) category.textContent = discoveryCategory(provider);
            if (duration) duration.remove();
            card.querySelector('.ph img')?.remove();
            return card;
        });
        rail.replaceChildren(...cards);
        if (!cards.length) {
            const empty = document.createElement('p');
            empty.className = 'mut';
            empty.textContent = 'No places or providers are available in this category.';
            rail.append(empty);
        }
        rail.hidden = false;
    }

    async function connectPublicCards() {
        if (!['home','town'].includes(document.body.dataset.page)) return;
        const rails = document.querySelectorAll('[data-live-discovery]');
        if (rails.length) {
            await providers.ready;
            for (const rail of rails) populatePublicCards(rail);
        }
        for (let card of document.querySelectorAll('.disc')) {
            const name = card.querySelector('h4')?.textContent.trim();
            const provider = providers.getProvider(card.dataset.liveProvider || name);
            if (!provider) continue;
            card.removeAttribute('data-go');
            // Separate viewing a place from starting a plan; avoid buttons inside a card link.
            if (card.tagName === 'A') {
                const article = document.createElement('article');
                for (const attribute of card.attributes) {
                    if (!['href','data-start-gather'].includes(attribute.name)) article.setAttribute(attribute.name, attribute.value);
                }
                article.innerHTML = card.innerHTML;
                card.replaceWith(article); card = article;
                const plan = document.createElement('button');
                plan.type = 'button'; plan.className = 'btn s mt16'; plan.textContent = 'Plan it with friends';
                plan.dataset.providerPlan = provider.id; card.querySelector('.bd')?.append(plan);
            }
            for (const plan of card.querySelectorAll('[data-go^="create"]')) {
                plan.removeAttribute('data-go'); plan.dataset.providerPlan = provider.id;
            }
            const picture = card.querySelector('.ph');
            const cover = provider.photos.find(photo => photo.cover) || provider.photos[0];
            if (picture) {
                const attributes = document.createElement('div');
                attributes.innerHTML = '<div ' + imageAttributes(provider) + '></div>';
                for (const attribute of attributes.firstChild.attributes) picture.setAttribute(attribute.name, attribute.value);
                let image = picture.querySelector('img');
                if (!image && cover?.url) {
                    image = document.createElement('img');
                    image.alt = provider.name; image.loading = 'lazy';
                    image.addEventListener('load', () => image.classList.add('ok'));
                    picture.classList.remove('local'); picture.append(image);
                }
                if (image && cover?.url) image.src = cover.url;
            }
        }
        for (const rail of rails) window.GatherPublic?.observeReveals(rail);
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', connectPublicCards);
    else connectPublicCards();
    window.GatherProviderUI = { detailsButton, imageAttributes, preferenceTabs, planServices, serviceCards, showDetails, matchingFallback, eventOffersView, loadEventOffers, canContact, reservationButton, serviceDiscoveryButton, connectPublicCards, refreshRequestStatuses };
})();
