/* Server-backed workspace saves. Sample workspaces keep their existing local handlers. */
(() => {
    const queues = new WeakMap();
    const workspaceUrl = id => '/api/hub/' + id;
    const visitModes = {
        'Walk in during opening hours': 'walk_in',
        'Ask before visiting': 'ask_first',
        'Scheduled times': 'scheduled'
    };
    const priceRanges = { '$ · under 8 JD': 'low', '$$ · 8–18 JD': 'medium', '$$$ · 18 JD+': 'high' };
    const tagKinds = { cuisine: 'cuisine', dietary: 'dietary', atmosphere: 'atmosphere', environment: 'setting',
        intensity: 'intensity', languages: 'language', expertise: 'expertise', tags: 'detail' };
    const number = value => value === '' || value == null ? null : Number(value);
    const clock = value => value?.length === 5 ? value + ':00' : value || null;

    async function get(url) {
        const response = await fetch(url, { headers: { Accept: 'application/json', 'X-Requested-With': 'XMLHttpRequest' } });
        if (!response.ok) {
            const error = new Error('Could not load the workspace.');
            error.status = response.status;
            throw error;
        }
        return response.json();
    }

    function load(id) { return get(workspaceUrl(id)); }

    function change(ws, path, body = {}, message, reload = true) {
        const next = (queues.get(ws) || Promise.resolve()).then(async () => {
            if (ws.readOnly) throw new Error('Your partner account is read-only.');
            await gatherPost(workspaceUrl(ws.partnerId) + '/' + path, body);
            if (reload) {
                const review = ws.setup?.reviewing ? ws.setup : null;
                Object.assign(ws, await load(ws.partnerId));
                if (ws.subscriptionState?.status === 'active' || path === 'unpublish') delete ws.publishGateError;
                if (review) ws.setup = review;
                HubWorkspace.refresh();
            }
            if (message) HubShell.toast(message);
            return true;
        }).catch(error => {
            if (path === 'publish' && error.status === 400 && error.message === ws.publishGate?.message) {
                ws.publishGateError = error.message;
                HubWorkspace.refresh();
                HubShell.toast(error.message, ws.publishGate.subscriptionUrl);
            } else HubShell.toast(error.message);
            return false;
        });
        queues.set(ws, next);
        return next;
    }

    async function loadMenu(ws) {
        try {
            ws.menu = await get(workspaceUrl(ws.partnerId) + '/menu');
            if (HubStore.state.workspace === ws && HubStore.state.wsTab === 'menu') HubWorkspace.refresh();
        } catch (error) {
            HubShell.toast(error.message);
        }
    }

    async function loadRequests(ws) {
        try {
            ws.inquiries = await get(workspaceUrl(ws.partnerId) + '/requests');
            ws.counts.requests = ws.inquiries.length;
            if (HubStore.state.workspace === ws && HubStore.state.wsTab === 'inquiries') HubWorkspace.refresh();
        } catch (error) {
            HubShell.toast(error.message);
        }
    }

    function requestAction(ws, id, action, message) {
        return change(ws, 'requests/' + id + '/' + action, {}, message);
    }

    function profile(ws) {
        const p = ws.profile;
        return change(ws, 'profile', {
            name: p.name, tagline: p.tagline, description: p.description, area: p.area, city: p.city,
            streetAddress: p.streetAddress, landmark: p.landmark, phone: p.phone, email: p.email, whatsapp: p.whatsapp,
            mapLocation: p.mapLocation, latitude: p.mapCoordinates?.latitude, longitude: p.mapCoordinates?.longitude,
            category: p.category, priceRange: priceRanges[p.price], experience: number(p.experience),
            mandatoryFeePerPerson: number(p.mandatoryFeePerPerson)
        }, null, false);
    }

    function capacity(ws) {
        const p = ws.type === 'restaurant' ? ws.profile.capacity : ws.profile;
        return change(ws, 'capacity', { minGroup: number(p.minGroup), maxGroup: number(p.maxGroup), seats: number(p.seats) }, null, false);
    }

    function hours(ws) {
        const hours = ws.profile.hours.map((day, weekday) => ({ weekday, closed: day.closed, open: clock(day.open),
            close: clock(day.close), rooftopOpen: clock(day.rooftopOpen) }));
        if (hours.some(day => !day.closed && (!day.open || !day.close || day.open === day.close))) return Promise.resolve(false);
        return change(ws, 'hours', { hours }, null, false);
    }

    function tags(ws, field) {
        const kind = tagKinds[field];
        if (kind) return change(ws, 'profile/tags', { kind, names: ws.profile[field] || [] }, null, false);
    }

    function settings(ws, field) {
        const s = ws.settings;
        return field === 'acceptGroups'
            ? change(ws, 'settings/accept-groups', { acceptGroups: s.acceptGroups }, null, false)
            : change(ws, 'settings', { emailAlerts: s.emailAlerts, autoReply: s.autoReply,
                showPrices: s.showPrices, bookingLink: s.bookingLink }, null, false);
    }

    function photo(ws, id, values, message) {
        const form = new FormData();
        for (const key of ['kind', 'palette', 'caption']) if (values[key] != null) form.set(key, values[key]);
        if (values.url instanceof File) form.set('photo', values.url);
        return change(ws, id ? 'gallery/' + id + '/edit' : 'gallery/add', form, message);
    }

    function activity(ws, id, values, tags) {
        return change(ws, id ? 'activities/' + id + '/edit' : 'activities/add', {
            name: values.name, category: values.category, description: values.desc, price: values.price,
            duration: values.duration, minGroup: values.minGroup, maxGroup: values.maxGroup, minAge: values.minAge || 0,
            mode: visitModes[values.mode], tags
        });
    }

    function session(ws, session, values) {
        if (session && session.booked !== values.booked) return HubShell.toast('Use Record a booking to add booked seats.');
        return change(ws, session ? 'sessions/' + session.id + '/edit' : 'sessions/add', {
            activityId: Number(values.activityId), date: values.date, time: clock(values.time), capacity: values.capacity,
            repeat: session ? 1 : Math.min(8, Math.max(1, Math.round(values.repeat)))
        }, session ? 'Session updated.' : 'Session added.');
    }

    function offer(ws, id, values) {
        return change(ws, id ? 'offers/' + id + '/edit' : 'offers/add', {
            title: values.title, description: values.desc, percent: values.value, menuItemId: number(values.mealId),
            start: values.start, end: values.end
        }, id ? 'Offer updated.' : 'Offer created.');
    }

    function guideService(ws) {
        const { scope, availability } = ws.service;
        if (!scope.trim() || !availability.trim()) return Promise.resolve(false);
        return change(ws, 'guide-service', { scope, availability }, null, false);
    }

    function menuItem(ws, item, values) {
        const input = {
            categoryId: Number(values.category), name: values.name, description: values.desc, price: values.price,
            photoUrl: typeof values.url === 'string' ? values.url : item?.url || null,
            isPopular: values.popular ?? Boolean(item?.popular), isSoldOut: values.soldOut ?? Boolean(item?.soldOut)
        };
        let body = input;
        if (values.url instanceof File) {
            body = new FormData();
            for (const [key, value] of Object.entries(input))
                if (value !== null && value !== undefined) body.set(key, value);
            body.set('photo', values.url);
        }
        return change(ws, item ? 'menu/items/' + item.id + '/edit' : 'menu/items/add', body,
            item ? 'Menu item updated.' : 'Menu item added.');
    }

    function currentChange(event) {
        const ws = HubStore.state.workspace;
        const input = event.target;
        if (!ws?.partnerId || ws.readOnly || ws.eventProfile || !input.closest('#hub')) return;
        if (input.matches('[data-pf="minGroup"],[data-pf="maxGroup"],[data-cap]')) capacity(ws);
        else if (input.matches('[data-pf],[data-map-edit]') && input.getAttribute('aria-invalid') !== 'true') profile(ws);
        else if (input.matches('[data-hr]')) hours(ws);
        else if (input.matches('[data-service]')) guideService(ws);
        else if (input.matches('[data-set]')) settings(ws, input.dataset.set);
    }

    async function saveSetup(ws, step) {
        if (step === 0) return profile(ws);
        if (step === 1 && ws.type === 'guide') return profile(ws);
        if (step === 1) return (await Promise.all([profile(ws), capacity(ws), hours(ws)])).every(Boolean);
        if (step === 3 && ws.type === 'guide') return guideService(ws);
        return true;
    }

    document.addEventListener('change', currentChange);
    window.HubApi = { load, loadMenu, loadRequests, requestAction, change, profile, capacity, hours, tags, settings, photo, activity, session, offer, guideService, menuItem, saveSetup };
})();