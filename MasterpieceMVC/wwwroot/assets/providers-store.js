/* One saved partner snapshot connects public listings, provider accounts and requests. */
(() => {
    'use strict';
    const STORAGE_KEY = 'gather.partners.v1';
    const SESSION_KEY = 'gather.provider.session.v1';
    // Member pages (preferences, combine, recommendations) do not load providers-data.js:
    // they read the visible partners from GET /api/providers once. The partner hub and admin still use the sample file.
    const fromServer = !window.GatherProviderData;
    const samples = fromServer ? [] : window.GatherProviderData.providers;
    const assetRoot = document.currentScript.src ? new URL('./', document.currentScript.src) : new URL('assets/', location.href);
    let serverSnapshot = null;

    function loadFromServer() {
        return fetch('/api/providers', { credentials: 'same-origin', headers: { Accept: 'application/json', 'X-Requested-With': 'XMLHttpRequest' } })
            .then(response => {
                if (!response.ok) throw new Error('GET /api/providers returned ' + response.status);
                return response.json();
            })
            .then(list => {
                samples.push(...list);
                serverSnapshot = { version: 1, applicationId: null, myApplicationIds: [], reports: [], promos: [],
                    // The server only returns visible partners, so every one is an approved request.
                    requests: list.map(provider => ({ id: provider.id, typeId: provider.type, status: 'approved',
                        business: provider.name, owner: provider.name, city: provider.city, area: provider.area,
                        details: {}, proof: {}, submitted: '', reason: '' })),
                    workspaces: Object.fromEntries(list.map(provider => [provider.id, provider.workspace])) };
            })
            .catch(error => {
                console.error('Providers could not be loaded.', error);
                serverSnapshot = { version: 1, requests: [], applicationId: null, myApplicationIds: [], workspaces: {}, reports: [], promos: [] };
            });
    }

    /* ---------- SHARED DATA ---------- */
    function readSnapshot() {
        if (fromServer) return serverSnapshot || { version: 1, requests: [], applicationId: null, myApplicationIds: [], workspaces: {}, reports: [], promos: [] };
        try {
            const saved = JSON.parse(window.GatherPreviewState.getItem(STORAGE_KEY));
            if (saved?.version === 1 && Array.isArray(saved.requests)) return saved;
        } catch (error) { /* A damaged demo save falls back to the sample accounts. */ }
        return { version: 1, requests: [], applicationId: null, myApplicationIds: [], workspaces: {}, reports: [], promos: [] };
    }

    function writeSnapshot(snapshot) {
        snapshot.savedAt = new Date().toISOString();
        window.GatherPreviewState.setItem(STORAGE_KEY, JSON.stringify(snapshot));
        window.dispatchEvent(new Event('gather:providers-changed'));
    }

    // Seed missing accounts once. Never replace a provider's saved edits.
    function seedAccounts() {
        const snapshot = readSnapshot();
        snapshot.workspaces ||= {};
        let changed = false;
        for (const provider of samples) {
            if (snapshot.requests.some(request => request.id === provider.id)) {
                const workspace = snapshot.workspaces[provider.id];
                if (workspace && !provider.destination && !workspace.subscriptions) {
                    workspace.subscriptions = [sampleSubscription()];
                    changed = true;
                }
                if (provider.type === 'guide' && workspace?.service && !Array.isArray(workspace.service.places)) {
                    workspace.service.places = structuredClone(provider.workspace.service.places || []);
                    changed = true;
                }
                // Enrich old sample accounts once; keep edited menus, galleries and sessions.
                if (workspace && !workspace.catalogSessionsV2) {
                    if (!workspace.sessions?.length && provider.workspace.sessions?.length &&
                        workspace.activities?.some(activity => activity.id === provider.workspace.sessions[0].activityId)) {
                        workspace.sessions = structuredClone(provider.workspace.sessions);
                    }
                    workspace.catalogSessionsV2 = true; changed = true;
                }
                if (workspace?.service && !workspace.serviceCatalogV2) {
                    const legacyScope = provider.type === 'guide'
                        ? 'Local guiding for your chosen itinerary, historical interpretation and neighbourhood walks. Transport and entrance tickets are arranged separately.'
                        : 'Birthday and graduation planning, decorations, venue coordination and supplier arrangements around your group’s brief.';
                    if (workspace.service.scope === legacyScope) {
                        workspace.service.scope = provider.workspace.service.scope;
                        workspace.service.pricing = provider.workspace.service.pricing;
                    }
                    workspace.profile.expertise ||= provider.workspace.profile.expertise;
                    workspace.profile.experience ||= provider.workspace.profile.experience;
                    workspace.serviceCatalogV2 = true;
                    changed = true;
                }
                continue;
            }
            snapshot.requests.push({ id: provider.id, typeId: provider.type, status: 'approved',
                business: provider.name, owner: provider.name, email: provider.email,
                phone: provider.workspace.profile.phone, city: provider.city, area: provider.area,
                details: {}, proof: {}, submitted: 'Sample account', reason: '' });
            const workspace = structuredClone(provider.workspace);
            if (provider.activityCategory && provider.planType !== 'other') {
                const today = new Intl.DateTimeFormat('en-CA',{timeZone:'Asia/Amman',year:'numeric',month:'2-digit',day:'2-digit'}).format(new Date());
                for (let day = 0; day < 14; day++) {
                    const date = new Date(today+'T12:00:00'); date.setDate(date.getDate()+day);
                    const iso = date.getFullYear()+'-'+String(date.getMonth()+1).padStart(2,'0')+'-'+String(date.getDate()).padStart(2,'0');
                    for (const time of ['15:00','18:00','20:00']) workspace.sessions.push({id:provider.id+'-demo-'+iso+'-'+time,
                        activityId:workspace.activities[0].id,date:iso,time,capacity:24,booked:4,status:'open'});
                }
            }
            workspace.catalogSessionsV2 = true;
            workspace.serviceCatalogV2 = true;
            if (!provider.destination) workspace.subscriptions = [sampleSubscription()];
            // The reference's Umm Qais photo is a bundled image, shared with its plan hero.
            for (const photo of [...workspace.gallery, ...(workspace.menu?.items || [])]) {
                if (photo.url.startsWith('../../assets/')) photo.url = new URL(photo.url.slice(13), assetRoot).href;
            }
            snapshot.workspaces[provider.id] = workspace;
            changed = true;
        }
        if (changed) writeSnapshot(snapshot);
    }

    function offerDate(days = 0) {
        const today = new Intl.DateTimeFormat('en-CA', {
            timeZone: 'Asia/Amman', year: 'numeric', month: '2-digit', day: '2-digit'
        }).format(new Date());
        const date = new Date(today + 'T12:00:00Z');
        date.setUTCDate(date.getUTCDate() + days);
        return date.toISOString().slice(0, 10);
    }

    function offerStatus(offer, date = offerDate()) {
        if (offer.ended || offer.end < date) return 'expired';
        return offer.start > date ? 'scheduled' : 'active';
    }

    /* ---------- PARTNER SUBSCRIPTIONS ----------
       Groups use Gather for free. A partner is public only during an active subscription.
       Each request is kept in workspace.subscriptions and an admin activates it. */
    function subscriptionPlans() {
        let settings = {};
        try { settings = JSON.parse(window.GatherPreviewState.getItem('gather.admin.v1'))?.settings || {}; } catch (error) { /* use the starting prices */ }
        const price = (value, start) => Number(value) > 0 ? Number(value) : start;
        return {
            trial: {id: 'trial', name: 'Free month', tag: 'New partners', chip: 'mint', months: 1, price: 0, per: 'month', note: 'Try Gather once, with nothing to pay.'},
            monthly: {id: 'monthly', name: 'Monthly', tag: 'Flexible', chip: 'lil', months: 1, price: price(settings.partnerMonthly, 15), per: 'month', note: 'Pay one month at a time. Nothing renews by itself.'},
            yearly: {id: 'yearly', name: 'Yearly', tag: 'Best value', chip: 'but', months: 12, price: price(settings.partnerYearly, 150), per: 'year', note: 'Twelve months with one payment.'}
        };
    }

    function addDays(iso, days) {
        const date = new Date(iso + 'T12:00:00Z');
        date.setUTCDate(date.getUTCDate() + days);
        return date.toISOString().slice(0, 10);
    }

    // The last day covered: 31 Jan + 1 month ends on 27 Feb, never in March.
    function lastDay(start, months) {
        const [year, month, day] = start.split('-').map(Number);
        const daysInMonth = new Date(Date.UTC(year, month - 1 + months + 1, 0)).getUTCDate();
        const next = new Date(Date.UTC(year, month - 1 + months, Math.min(day, daysInMonth), 12));
        return addDays(next.toISOString().slice(0, 10), -1);
    }

    function sampleSubscription() {
        const startsOn = offerDate(-30);
        return {id: 'sub-sample', plan: 'yearly', price: 150, reference: 'SAMPLE', status: 'active',
            requestedOn: startsOn, startsOn, endsOn: lastDay(startsOn, 12), reason: ''};
    }

    function subscriptionState(workspace) {
        const today = offerDate();
        const shown = item => item.status !== 'active' ? item.status :
            item.startsOn > today ? 'scheduled' : item.endsOn < today ? 'expired' : 'active';
        const all = (workspace?.subscriptions || []).map(item => ({...item, shown: shown(item)}));
        const current = all.find(item => item.shown === 'active');
        const pending = all.find(item => item.status === 'pending');
        const last = all.at(-1);
        const ends = all.filter(item => item.status === 'active').map(item => item.endsOn).sort().at(-1) || '';
        const status = current ? 'active' : pending ? 'pending' : last?.status === 'rejected' ? 'rejected' : ends && ends < today ? 'expired' : 'none';
        return {status, current, pending, last, endsOn: ends,
            daysLeft: current ? Math.round((new Date(ends) - new Date(today)) / 86400000) + 1 : 0,
            canTry: !all.some(item => item.plan === 'trial' && item.status !== 'rejected') && !all.some(item => item.status === 'active'),
            history: all.reverse()};
    }

    // Destinations are places added by Gather, so they never need a subscription.
    function hasSubscription(id, workspace) {
        if (fromServer) return true;   // PartnerVisibility already checked the subscription on the server.
        return Boolean(samples.find(provider => provider.id === id)?.destination) || subscriptionState(workspace).status === 'active';
    }

    function requestSubscription(id, planId, reference) {
        const snapshot = readSnapshot();
        const workspace = snapshot.workspaces?.[id];
        const plan = subscriptionPlans()[planId];
        if (!workspace || snapshot.requests.find(item => item.id === id)?.status !== 'approved') throw new Error('Only approved partners can subscribe.');
        if (!plan) throw new Error('Choose a plan.');
        const state = subscriptionState(workspace);
        if (state.pending) throw new Error('You already have a request waiting for Gather.');
        if (plan.id === 'trial' && !state.canTry) throw new Error('You have already used your free month.');
        reference = String(reference || '').trim();
        if (plan.price && reference.length < 4) throw new Error('Enter the payment reference from your receipt.');
        (workspace.subscriptions ||= []).push({id: 'sub-' + Date.now().toString(36), plan: plan.id, price: plan.price,
            reference: plan.price ? reference.slice(0, 100) : '', status: 'pending', requestedOn: offerDate(), startsOn: '', endsOn: '', reason: ''});
        writeSnapshot(snapshot);
    }

    // Admin decision. An early renewal starts after the days already paid for.
    function decideSubscription(id, subscriptionId, accepted, reason = '') {
        const snapshot = readSnapshot();
        const workspace = snapshot.workspaces?.[id];
        const item = workspace?.subscriptions?.find(entry => entry.id === subscriptionId);
        if (!item || item.status !== 'pending') throw new Error('This request was already handled.');
        if (accepted) {
            const today = offerDate(), {endsOn} = subscriptionState(workspace);
            item.startsOn = endsOn >= today ? addDays(endsOn, 1) : today;
            item.endsOn = lastDay(item.startsOn, subscriptionPlans()[item.plan].months);
        }
        item.status = accepted ? 'active' : 'rejected';
        item.reason = accepted ? '' : reason;
        (workspace.notices ||= []).push({id: 'notice-' + Date.now(), read: false,
            text: accepted ? 'Your subscription is active from ' + item.startsOn + ' to ' + item.endsOn + '.' : 'Your subscription request was not accepted: ' + reason});
        writeSnapshot(snapshot);
    }

    function groupOffers(provider, date = offerDate()) {
        if (provider.type !== 'restaurant' || !isPublic(provider)) return [];
        return (provider.workspace.offers || []).filter(offer =>
            offer.start && offer.end && offer.mod?.status !== 'hidden' &&
            (!offer.mealId || provider.workspace.menu?.items.some(item => item.id === offer.mealId && !item.soldOut && item.mod?.status !== 'hidden')) &&
            offerStatus(offer, date || offerDate()) === 'active');
    }

    function listingFacts(profile) {
        const list = value => Array.isArray(value) ? value : value ? [value] : [];
        return [...new Set([...list(profile.cuisine), ...list(profile.dietary), ...list(profile.atmosphere),
            ...list(profile.environment), ...list(profile.tags)])];
    }

    function activityGroup(value) {
        const name = String(value || '');
        if (/padel|paddle|football|basketball|tennis|sport|court/i.test(name)) return 'Sports & courts';
        if (/hik|cycl|climb|adventure/i.test(name)) return 'Outdoor & adventure';
        if (/bowl|escape|board|game/i.test(name)) return 'Games & challenges';
        if (/workshop|art|craft|pottery/i.test(name)) return 'Creative & workshops';
        if (/water|swim|div/i.test(name)) return 'Water & swimming';
        if (/karaoke|music|entertain/i.test(name)) return 'Music & entertainment';
        return name;
    }

    function getProvider(id) {
        const sample = samples.find(provider => provider.id === id || provider.name === id || provider.aliases?.includes(id));
        const snapshot = readSnapshot();
        const request = snapshot.requests.find(request => request.id === (sample?.id || id));
        const workspace = snapshot.workspaces?.[request?.id];
        if (!request || !workspace) return null;
        // Existing tags are provider-authored facts; use them when older saves lack structured fields.
        const profile = {...workspace.profile};
        const tags = profile.tags || [];
        if (!profile.dietary) profile.dietary = tags.filter(tag => /vegetarian|vegan|gluten|allerg/i.test(tag));
        if (!profile.atmosphere) profile.atmosphere = tags.filter(tag => /quiet|lively|rooftop|garden/i.test(tag));
        if (!profile.environment) profile.environment = tags.filter(tag => /indoor|outdoor/i.test(tag));
        const publicWorkspace = {...workspace, profile};
        return { ...sample, id: request.id, type: request.typeId, name: workspace.profile.name,
            email: workspace.profile.email, city: workspace.profile.city, area: workspace.profile.area,
            category: workspace.profile.category || sample?.category || request.typeId,
            activityCategory: workspace.profile.category || sample?.activityCategory || request.details?.category,
            tags: listingFacts(profile),
            description: workspace.profile.description, photos: workspace.gallery || [], workspace: publicWorkspace,
            status: request.status, published: workspace.published };
    }

    function isPublic(provider) {
        if (!provider || provider.status !== 'approved' || !provider.published) return false;
        if (!hasSubscription(provider.id, provider.workspace)) return false;
        const service = provider.workspace.service;
        return !service || (service.mod?.status !== 'hidden' && service.active !== false && service.status !== 'paused');
    }

    function findProvider(item) {
        if (!item) return null;
        return getProvider(item.providerId || item.id) || getProvider(item.name || item);
    }

    function available(type) {
        return readSnapshot().requests.filter(request => request.typeId === type)
            .map(request => getProvider(request.id)).filter(isPublic);
    }

    function guidePlaces(provider) {
        return Array.isArray(provider?.workspace.service?.places) ? provider.workspace.service.places.filter(place => place.mod?.status !== 'hidden') : [];
    }

    function guideRate(place) {
        if (!place.price) return 'Price by agreement';
        const unit = {hour: 'hour', session: 'session'}[place.rateUnit] || 'group';
        return place.price + ' JD / ' + unit;
    }

    function guideCovers(provider, place) {
        const normalize = value => String(value || '').trim().toLocaleLowerCase();
        return guidePlaces(provider).some(entry => normalize(entry.name) === normalize(place));
    }

    function activityCategories() {
        return [['Sports & courts', 'bowl1'], ['Outdoor & adventure', 'hike1'],
            ['Games & challenges', 'games1'], ['Creative & workshops', 'museum3'],
            ['Water & swimming', 'deadsea'], ['Music & entertainment', 'friends2'], ['Open to anything', 'friends2']];
    }

    /* ---------- DEMO SIGN-IN ---------- */
    function signIn(email, password) {
        const provider = samples.find(provider => !provider.destination && getProvider(provider.id)?.email.toLowerCase() === email.trim().toLowerCase());
        if (!provider || password !== provider.password) return false;
        window.GatherPreviewState.setItem(SESSION_KEY, provider.id);
        return true;
    }

    function session() {
        try {
            const provider = getProvider(window.GatherPreviewState.getItem(SESSION_KEY));
            return provider?.destination ? null : provider;
        }
        catch (error) { return null; }
    }

    function signOut() { window.GatherPreviewState.removeItem(SESSION_KEY); }

    function photoURL(key) {
        const url = fromServer
            ? (key === 'sunset' ? 'img/sunset.jpg' : key ? 'img/providers/' + key + '.jpg' : '')
            : window.GatherProviderData.photos?.[key];
        return url ? new URL(url, assetRoot).href : '';
    }

    /* ---------- REQUESTS TO THE SAME PROVIDER INBOX ---------- */
    function sendRequest(id, values, roomId, plan = null) {
        const provider = getProvider(id);
        if (!isPublic(provider)) throw new Error('This provider is not available for new requests.');
        const brief = plan?.intent === 'brief' && provider.type === 'events' && plan.type === 'other';
        const chosen = plan?.stage === 'final' && (plan.winningProviderId === id || plan.type === 'tourism' && provider.type === 'guide');
        if (!brief && !chosen) throw new Error('Your group must vote and lock a choice before contacting this provider.');
        if (provider.type === 'guide' && !guideCovers(provider, plan?.place)) {
            throw new Error('This guide does not list your chosen place. Choose a guide who covers this destination.');
        }
        const existing = provider.workspace.inquiries?.find(request => request.roomId === roomId &&
            (request.plan?.intent === plan?.intent || provider.type === 'events'));
        const acceptingOffer = existing?.plan?.intent === 'brief' && chosen;
        // Sending twice opens the same conversation and never creates another booking.
        if (existing && existing.status !== 'Declined' && !acceptingOffer) return existing;
        if (!Number.isInteger(Number(values.size)) || Number(values.size) < 1) throw new Error('Use a positive whole group size.');
        if (provider.type === 'activity' && !plan?.sessionId) throw new Error('This plan has no available session. Update the group preferences before reserving.');
        if (plan?.sessionId) {
            const session = provider.workspace.sessions?.find(item => item.id === plan.sessionId);
            if (!session || session.status !== 'open' || Number(values.size) > session.capacity - (session.booked || 0)) {
                throw new Error('There are not enough places in this session. Choose another session or ask the provider.');
            }
        }
        const snapshot = readSnapshot();
        const workspace = snapshot.workspaces[id];
        const request = { id: 'inquiry-' + Date.now().toString(36), from: values.name,
            room: plan?.name || values.occasion || 'Group plan', roomId, date: values.date, time: plan?.time,
            plan, unitId: plan?.sessionId || undefined, size: Number(values.size),
            budget: Number(values.budget), note: values.note, status: 'New', replies: [], timeline: [],
            budgetScope: 'total',
            ref: provider.type === 'guide' ? 'Guiding: ' + (plan?.place || 'Group trip') : provider.type === 'events' ? 'Event planning brief' :
                'Reservation request' + (plan?.sessionLabel ? ' · ' + plan.sessionLabel : '') };
        workspace.inquiries ||= [];
        if (existing) {
            // Update the entry inside the snapshot being saved, not a separate public copy.
            const savedRequest = workspace.inquiries.find(entry => entry.id === existing.id);
            Object.assign(savedRequest, {status: 'New', plan, unitId: request.unitId, date: request.date,
                time: request.time, size: request.size, budget: request.budget, note: request.note,
                offerReady: acceptingOffer ? false : existing.offerReady});
            writeSnapshot(snapshot);
            return savedRequest;
        }
        workspace.inquiries.unshift(request);
        writeSnapshot(snapshot);
        return request;
    }

    // Every published event manager receives the same short brief, once per plan.
    function sendEventBrief(room) {
        const managers = available('events');
        for (const provider of managers) {
            const plan = {roomId: room.id, name: room.name, type: 'other', intent: 'brief',
                occasion: room.occasion, date: room.startDate, time: '', size: room.members.length,
                budget: room.totalBudget, place: room.name, stage: 'recs'};
            sendRequest(provider.id, {name: room.members[0]?.name || 'Group host',
                occasion: room.occasion, date: room.startDate, size: room.members.length,
                budget: room.totalBudget, note: ''}, room.id, plan);
        }
        return managers.length;
    }

    // This prototype ranks submitted quotes by budget fit, then price. It never invents offers.
    function eventOffers(room) {
        return available('events').map(provider => {
            const request = provider.workspace.inquiries?.find(item => item.roomId === room.id && item.status !== 'Declined');
            const quote = request?.quote;
            if (!quote || quote.date !== room.startDate || !Number.isFinite(quote.total) || quote.total <= 0) return null;
            const withinBudget = quote.total <= room.totalBudget;
            return {provider, request, quote, withinBudget};
        }).filter(Boolean).sort((a, b) => Number(b.withinBudget) - Number(a.withinBudget) ||
            a.quote.total - b.quote.total || a.provider.name.localeCompare(b.provider.name)).slice(0, 3);
    }

    if (!fromServer) seedAccounts();
    // Pages await this before their first render.
    const ready = fromServer ? loadFromServer() : Promise.resolve();
    window.GatherProviders = { STORAGE_KEY, ready, samples, readSnapshot, getProvider, findProvider,
        isPublic, available, guidePlaces, guideRate, guideCovers, activityCategories, activityGroup, listingFacts, offerDate, offerStatus, groupOffers, signIn, signOut, session,
        sendRequest, sendEventBrief, eventOffers, photoURL, hasSubscription,
        subscriptions: {plans: subscriptionPlans, state: subscriptionState, request: requestSubscription, decide: decideSubscription} };
})();
