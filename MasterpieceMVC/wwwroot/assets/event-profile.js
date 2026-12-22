/* Real event profiles in the existing partner workspace and organizer modal. */
(() => {
    const esc = HubVisuals.esc;
    const { sectionHead, photoTile, sections, actions } = HubWorkspace;
    const tabs = [['about', 'About'], ['packages', 'Packages'], ['past-events', 'Past events'], ['features', 'Features']];
    const price = value => esc(HubWS.jd(value));
    const add = (action, label) => `<button class="btn" data-ws="${action}">+ ${label}</button>`;
    const control = (action, id, label) => `<button data-ws="${action}" data-id="${id}">${label}</button>`;
    const empty = message => `<div class="h-panel"><p class="mut">${message}</p></div>`;
    const field = (label, key, value, type = 'text') =>
        `<label class="field"><span>${label}</span><input class="in" type="${type}" name="${key}" data-pf="${key}" value="${esc(value)}" ${['name','email','phone','city'].includes(key) ? 'required' : ''}></label>`;

    function about(p) {
        const location = [p.streetAddress, p.area, p.city].filter(Boolean).join(', ');
        const map = GatherPartnerLocation.url(p.mapLocation || (p.latitude != null && p.longitude != null ? p.latitude + ',' + p.longitude : ''));
        return `<div class="h-two"><section class="h-panel"><h2>Contact</h2>
            <p>Email: ${esc(p.email)}</p><p>Phone: ${esc(p.phone)}</p>${p.whatsapp ? `<p>WhatsApp: ${esc(p.whatsapp)}</p>` : ''}
            </section><section class="h-panel"><h2>Location</h2><p>${esc(location)}</p>
            ${map ? `<a class="h-linkbtn" href="${esc(map)}" target="_blank" rel="noopener noreferrer">Open map</a>` : ''}</section></div>`;
    }

    // The cities this organiser serves. The server matches event briefs by them; no saved list means the home city only.
    function serviceCities(ws) {
        if (!ws.serviceCityIds) { loadServiceCities(ws); return ''; }
        const chosen = new Set(ws.serviceCityIds);
        return `<form class="h-panel" style="margin:18px 0" data-service-cities><h2>Cities you serve</h2>
            <p class="mut">You receive event briefs only from these cities.</p>
            <div class="h-chips">${[...(HubData.cityIds || [])].map(([name, id]) => `<label class="h-consent">
                <input type="checkbox" name="city" value="${id}" ${chosen.has(id) ? 'checked' : ''}> ${esc(name)}</label>`).join('')}</div>
            <button type="submit" class="btn" style="margin-top:14px">Save cities</button></form>`;
    }

    async function loadServiceCities(ws) {
        if (ws.serviceCitiesRequested) return;
        ws.serviceCitiesRequested = true;
        try {
            const response = await fetch('/api/hub/' + ws.partnerId + '/service-cities',
                { headers: { Accept: 'application/json', 'X-Requested-With': 'XMLHttpRequest' } });
            if (!response.ok) return;
            ws.serviceCityIds = (await response.json()).cityIds;
            if (HubStore.state.workspace === ws && HubStore.state.wsTab === 'about') HubWorkspace.refresh();
        } catch (error) { console.error(error); }
    }

    document.addEventListener('submit', async event => {
        const form = event.target.closest('[data-service-cities]');
        if (!form) return;
        event.preventDefault();
        const ws = HubStore.state.workspace, button = form.querySelector('[type="submit"]');
        const cityIds = new FormData(form).getAll('city').map(Number);
        button.disabled = true;
        try {
            await gatherPut('/api/hub/' + ws.partnerId + '/service-cities', { cityIds });
            ws.serviceCityIds = cityIds;
            HubShell.toast('Cities saved.');
        } catch (error) { HubShell.toast(error.message); }
        finally { button.disabled = false; }
    });

    sections['events.about'] = ws => {
        const p = ws.profile;
        return sectionHead('this is you', 'About', 'Share how groups can reach you and where you work.',
            '<button class="btn y" data-ws="tab" data-tab="preview">See preview</button>') +
            `<form data-event-about><div class="h-two"><section class="h-panel"><h2>Contact</h2>${field('Business name', 'name', p.name)}
                ${field('Email', 'email', p.email, 'email')}${field('Phone', 'phone', p.phone, 'tel')}
                ${field('WhatsApp', 'whatsapp', p.whatsapp, 'tel')}
            </section><section class="h-panel"><h2>Location</h2>
                <div class="setup-fields">${field('District or neighbourhood', 'area', p.area)}${field('City', 'city', p.city)}</div>
                ${field('Street and building number', 'streetAddress', p.streetAddress)}${GatherPartnerLocation.field(p, [], true)}
            </section></div><button type="submit" class="btn">Save details</button></form>
            ${serviceCities(ws)}<section class="h-panel"><h2>How people find you</h2>
                <button class="btn ghost" data-organizer-browser>See the group’s organizer directory →</button>
                ${ws.published && ws.subscriptionState?.status === 'active'
                    ? `<a class="btn ghost" href="?organizer=${ws.partnerId}">View public profile</a>` : ''}
            </section>`;
    };

    document.addEventListener('submit', async event => {
        const form = event.target.closest('[data-event-about]');
        if (!form) return;
        event.preventDefault();
        const ws = HubStore.state.workspace;
        if (!ws?.eventProfile || ws.readOnly) return;
        const payload = Object.fromEntries(new FormData(form));
        const location = form.querySelector('[data-map-edit]').value.trim();
        const map = location ? GatherPartnerLocation.url(location) : '';
        if (location && !map) return HubShell.toast('Enter a valid Maps link or coordinates.');
        const coordinates = GatherPartnerLocation.coordinates(map);
        const submit = event.submitter || form.querySelector('[type="submit"]');
        submit.disabled = true;
        try {
            await HubApi.change(ws, 'about', { ...payload, mapLocation: map,
                latitude: coordinates?.latitude, longitude: coordinates?.longitude }, 'About details saved.');
        } finally { submit.disabled = false; }
    });

    function photoButton(action, kind, owner, label, id = '') {
        return `<button data-ws="${action}" data-kind="${kind}" data-owner="${owner}" data-id="${id}">${label}</button>`;
    }

    function gallery(row, kind, editing) {
        return `<div class="h-gallery">${row.photos.map(photo => `<figure class="h-snap">${photoTile(photo)}
            <figcaption><span class="hand">${esc(photo.caption)}</span>${editing ? `<div class="h-mini">
                ${photoButton('event-photo-edit', kind, row.id, 'Edit', photo.id)}
                ${photoButton('event-photo-remove', kind, row.id, 'Remove', photo.id)}</div>` : ''}
            </figcaption></figure>`).join('')}</div>`;
    }

    function packages(rows, editing) {
        return `<div class="h-rows">${rows.map(row => `<article class="h-panel">
            <div class="h-row-between"><h2>${esc(row.title)}</h2><b>${price(row.price)}</b></div>
            <p class="mut">${esc(row.included)}</p>${row.isHidden ? '<span class="chip sm coral">Hidden</span>' : ''}
            ${gallery(row, 'packages', editing)}${editing ? `<div class="h-mini">
                ${control('event-package-edit', row.id, 'Edit')}
                ${control('event-package-toggle', row.id, row.isHidden ? 'Show' : 'Hide')}
                ${photoButton('event-photo-add', 'packages', row.id, '+ Add photo')}</div>` : ''}
            </article>`).join('') || empty('No packages listed yet.')}</div>`;
    }

    function pastEvents(rows, editing) {
        return `<div class="h-rows">${rows.map(row => `<article class="h-panel">
            <div class="h-row-between"><h2>${esc(row.title)}</h2><time datetime="${esc(row.heldOn)}">${esc(row.heldOn)}</time></div>
            <p class="mut">${esc(row.description)}</p>${gallery(row, 'past-events', editing)}${editing ? `<div class="h-mini">
                ${control('past-event-edit', row.id, 'Edit')}${control('past-event-remove', row.id, 'Remove')}
                ${photoButton('event-photo-add', 'past-events', row.id, '+ Add photo')}</div>` : ''}
            </article>`).join('') || empty('No past events listed yet.')}</div>`;
    }

    function features(rows, editing) {
        return `<div class="h-rows">${rows.map(row => `<article class="h-panel">
            <div class="h-row-between"><h2>${esc(row.name)}</h2><b>${price(row.price)} ${row.unit === 'per_guest' ? 'per guest' : 'per event'}</b></div>
            ${row.isHidden ? '<span class="chip sm coral">Hidden</span>' : ''}
            ${editing ? `<div class="h-mini">${control('event-feature-edit', row.id, 'Edit')}
                ${control('event-feature-toggle', row.id, row.isHidden ? 'Show' : 'Hide')}</div>` : ''}
            </article>`).join('') || empty('No features listed yet.')}</div>`;
    }

    sections['events.packages'] = ws => sectionHead('your offers', 'Packages', 'Show what each package includes.',
        add('event-package-add', 'Add package')) + packages(ws.eventProfile.packages, true);
    sections['events.past-events'] = ws => sectionHead('your portfolio', 'Past events', 'Show groups the events you have organized.',
        add('past-event-add', 'Add past event')) + pastEvents(ws.eventProfile.pastEvents, true);
    sections['events.features'] = ws => sectionHead('make it theirs', 'Features', 'Price extras per event or per guest.',
        add('event-feature-add', 'Add feature')) + features(ws.eventProfile.features, true);

    const samplePreview = sections['events.preview'];
    sections['events.preview'] = ws => !ws.eventProfile ? samplePreview(ws) :
        sectionHead('your public listing', 'How people see you', 'Preview the details groups will see.') +
        `<div class="h-pv-bar"><span>${ws.published ? 'Published' : 'Draft — visible only to you'}</span>
            <button class="btn small" data-ws="publish">${ws.published ? 'Unpublish' : 'Publish listing'}</button></div>
            <article class="h-panel"><h2>${esc(ws.profile.name)}</h2><p>${esc(ws.profile.tagline)}</p><p>${esc(ws.profile.description)}</p></article>
            ${about(ws.profile)}<h2>Packages</h2>${packages(ws.eventProfile.packages.filter(row => !row.isHidden))}
            <h2>Past events</h2>${pastEvents(ws.eventProfile.pastEvents)}
            <h2>Features</h2>${features(ws.eventProfile.features.filter(row => !row.isHidden))}`;

    const find = (rows, id) => rows.find(row => row.id === Number(id));
    const title = { key: 'title', label: 'Title', required: true };
    const amount = { key: 'price', label: 'Price in JD', type: 'number', min: 0.01, step: 0.01, required: true };

    function packageForm(ws, row) {
        HubUI.openForm({ title: row ? 'Edit package' : 'Add package', submitLabel: 'Save package', values: row || { sortOrder: ws.eventProfile.packages.length },
            fields: [title, { key: 'included', label: 'What is included?', type: 'textarea', required: true }, amount,
                { key: 'sortOrder', label: 'Display order', type: 'number', min: 0, step: 1, required: true }],
            onSave: value => HubApi.change(ws, row ? 'packages/' + row.id + '/edit' : 'packages/add', value, 'Package saved.') });
    }
    actions['event-package-add'] = (_, ws) => packageForm(ws);
    actions['event-package-edit'] = (t, ws) => packageForm(ws, find(ws.eventProfile.packages, t.dataset.id));
    actions['event-package-toggle'] = (t, ws) => {
        const row = find(ws.eventProfile.packages, t.dataset.id);
        return HubApi.change(ws, 'packages/' + row.id + '/' + (row.isHidden ? 'show' : 'hide'));
    };

    function pastEventForm(ws, row) {
        HubUI.openForm({ title: row ? 'Edit past event' : 'Add past event', submitLabel: 'Save event', values: row || {},
            fields: [title, { key: 'heldOn', label: 'Date held', type: 'date', required: true },
                { key: 'description', label: 'Description', type: 'textarea', required: true }],
            onSave: value => HubApi.change(ws, row ? 'past-events/' + row.id + '/edit' : 'past-events/add', value, 'Past event saved.') });
    }
    actions['past-event-add'] = (_, ws) => pastEventForm(ws);
    actions['past-event-edit'] = (t, ws) => pastEventForm(ws, find(ws.eventProfile.pastEvents, t.dataset.id));
    actions['past-event-remove'] = (t, ws) => HubUI.confirm({ title: 'Remove past event?',
        message: 'This event and its photos will be removed from your profile.', yesLabel: 'Remove event',
        onYes: () => HubApi.change(ws, 'past-events/' + t.dataset.id + '/remove', {}, 'Past event removed.') });

    function featureForm(ws, row) {
        HubUI.openForm({ title: row ? 'Edit feature' : 'Add feature', submitLabel: 'Save feature', values: row || { unit: 'per_event' },
            fields: [{ key: 'name', label: 'Feature name', required: true }, amount,
                { key: 'unit', label: 'Charge', type: 'select', options: [['per_event', 'Per event'], ['per_guest', 'Per guest']] }],
            onSave: value => HubApi.change(ws, row ? 'features/' + row.id + '/edit' : 'features/add', value, 'Feature saved.') });
    }
    actions['event-feature-add'] = (_, ws) => featureForm(ws);
    actions['event-feature-edit'] = (t, ws) => featureForm(ws, find(ws.eventProfile.features, t.dataset.id));
    actions['event-feature-toggle'] = (t, ws) => {
        const row = find(ws.eventProfile.features, t.dataset.id);
        return HubApi.change(ws, 'features/' + row.id + '/' + (row.isHidden ? 'show' : 'hide'));
    };

    function photoForm(target, ws, editing) {
        const { kind, owner, id } = target.dataset;
        const row = find(kind === 'packages' ? ws.eventProfile.packages : ws.eventProfile.pastEvents, owner);
        const photo = editing ? find(row.photos, id) : null;
        HubUI.openForm({ title: photo ? 'Edit photo' : 'Add a photo', submitLabel: 'Save photo',
            values: photo || { kind: 'table', palette: 'sunset' }, fields: [
                { key: 'url', label: 'Upload a photo (optional)', type: 'file' },
                { key: 'kind', label: 'Or choose a Gather scene', type: 'select', options: [['table', 'Table'], ['friends', 'Friends'], ['city', 'City'], ['night', 'Night']] },
                { key: 'palette', label: 'Color mood', type: 'select', options: Object.keys(HubWS.palettes) },
                { key: 'caption', label: 'Caption', required: true }
            ], onSave: value => {
                const form = new FormData();
                for (const key of ['kind', 'palette', 'caption']) form.set(key, value[key]);
                if (value.url instanceof File) form.set('photo', value.url);
                return HubApi.change(ws, kind + '/' + owner + '/photos/' + (editing ? id + '/edit' : 'add'), form, 'Photo saved.');
            } });
    }
    actions['event-photo-add'] = (t, ws) => photoForm(t, ws, false);
    actions['event-photo-edit'] = (t, ws) => photoForm(t, ws, true);
    actions['event-photo-remove'] = (t, ws) => HubUI.confirm({ title: 'Remove this photo?',
        message: 'The photo will be removed from this entry.', yesLabel: 'Remove photo',
        onYes: () => HubApi.change(ws, t.dataset.kind + '/' + t.dataset.owner + '/photos/' + t.dataset.id + '/remove') });

    async function fetchPublic(path) {
        const response = await fetch('/api/providers/event-organizers' + path, { headers: { Accept: 'application/json' } });
        if (!response.ok) throw new Error(response.status === 404 ? 'This organizer profile is unavailable.' : 'Could not load organizers.');
        return response.json();
    }

    let selected;
    let fromDirectory;
    function publicTab(tab) {
        const { about: info, sections: data } = selected;
        const view = {
            about: () => about(info), packages: () => packages(data.packages), 'past-events': () => pastEvents(data.pastEvents),
            features: () => features(data.features)
        }[tab];
        if (!view) return;
        HubUI.info(`<div class="organizer-browser"><h2>${esc(info.name)}</h2>
            <nav class="h-ws-tabs" aria-label="Organizer profile">${tabs.map(([key, label]) =>
                `<button class="${key === tab ? 'on' : ''}" aria-pressed="${key === tab}" data-event-public-tab="${key}">${label}</button>`).join('')}</nav>
            ${view()}${fromDirectory ? '<button class="btn ghost" data-organizer-browser>Back to results</button>' : ''}</div>`);
    }

    async function openPublic(id, directory = false) {
        if (!/^\d+$/.test(String(id))) return;
        try {
            selected = await fetchPublic('/' + id);
            fromDirectory = directory;
            publicTab('about');
        } catch (error) { HubShell.toast(error.message); }
    }
    document.addEventListener('click', event => {
        const button = event.target.closest('[data-event-public-tab]');
        if (button && selected) {
            publicTab(button.dataset.eventPublicTab);
            document.querySelector('[data-event-public-tab="' + button.dataset.eventPublicTab + '"]')?.focus();
        }
    });
    window.HubEventProfile = { tabs, openPublic, directory: () => fetchPublic('') };
})();