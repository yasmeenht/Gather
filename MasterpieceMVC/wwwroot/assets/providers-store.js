/* The visible partners and places, read once from GET /api/providers.
   The server already leaves out hidden, unpublished and unsubscribed partners. */
(() => {
    'use strict';
    const assetRoot = document.currentScript.src ? new URL('./', document.currentScript.src) : new URL('assets/', location.href);
    let list = [];
    let loading = null;

    function load() {
        return fetch('/api/providers', { credentials: 'same-origin', headers: { Accept: 'application/json', 'X-Requested-With': 'XMLHttpRequest' } })
            .then(response => {
                if (!response.ok) throw new Error('GET /api/providers returned ' + response.status);
                return response.json();
            })
            .then(rows => { list = rows; })
            .catch(error => console.error('Providers could not be loaded.', error));
    }

    /* ---------- OFFERS AND FACTS ---------- */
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

    /* ---------- FINDING A PROVIDER ---------- */
    function getProvider(id) {
        const row = list.find(provider => provider.id === id || provider.name === id || provider.aliases?.includes(id));
        if (!row) return null;
        // Tags are provider-authored facts; use them where the structured fields are empty.
        const profile = {...row.workspace.profile};
        const tags = profile.tags || [];
        if (!profile.dietary) profile.dietary = tags.filter(tag => /vegetarian|vegan|gluten|allerg/i.test(tag));
        if (!profile.atmosphere) profile.atmosphere = tags.filter(tag => /quiet|lively|rooftop|garden/i.test(tag));
        if (!profile.environment) profile.environment = tags.filter(tag => /indoor|outdoor/i.test(tag));
        const workspace = {...row.workspace, profile};
        return {...row, name: profile.name, email: profile.email, city: profile.city, area: profile.area,
            category: profile.category || row.category || row.type, activityCategory: profile.category || row.activityCategory,
            tags: listingFacts(profile), description: profile.description, photos: workspace.gallery || [], workspace,
            published: workspace.published};
    }

    function isPublic(provider) {
        if (!provider?.published) return false;
        const service = provider.workspace.service;
        return !service || (service.mod?.status !== 'hidden' && service.active !== false && service.status !== 'paused');
    }

    function findProvider(item) {
        if (!item) return null;
        return getProvider(item.providerId || item.id) || getProvider(item.name || item);
    }

    function all() { return list.map(provider => getProvider(provider.id)).filter(isPublic); }

    function available(type) { return all().filter(provider => provider.type === type); }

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

    function photoURL(key) {
        const url = key === 'sunset' ? 'img/sunset.jpg' : key ? 'img/providers/' + key + '.jpg' : '';
        return url ? new URL(url, assetRoot).href : '';
    }

    window.GatherProviders = {
        // Pages await this before their first render. The list is only requested when a page asks for it.
        get ready() { return loading ??= load(); },
        getProvider, findProvider, isPublic, all, available, guidePlaces, guideRate, guideCovers, activityCategories, activityGroup,
        listingFacts, offerDate, offerStatus, groupOffers, photoURL
    };
})();
