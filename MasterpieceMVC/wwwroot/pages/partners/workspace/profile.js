// profile.js
/* Profile (basics, location, capacity, opening hours) and the photo Gallery.
   Text fields write straight into the workspace data as you type, so every other screen is always current. */
(() => {
    'use strict';
    const { esc } = HubVisuals, W = HubWS, WS = HubWorkspace;
    const prices = ['$ · under 8 JD', '$$ · 8–18 JD', '$$$ · 18 JD+'];
    const sceneOptions = Object.keys(ART).map(key => [key, key[0].toUpperCase() + key.slice(1)]);
    const paletteOptions = Object.keys(W.palettes).map(key => [key, key[0].toUpperCase() + key.slice(1)]);

    const input = (label, key, value, extra = '') => `<label class="field"><span>${label}</span><input class="in" data-pf="${key}" value="${esc(value)}" ${extra}></label>`;

    WS.sections.profile = ws => {
        const p = ws.profile, cap = p.capacity;
        const priceChips = prices.map(name => `<button type="button" class="h-pick-chip ${p.price === name ? 'on' : ''}" data-ws="price" data-value="${esc(name)}">${esc(name)}</button>`).join('');
        const hours = WS.hoursPanel(ws);
        return `${WS.sectionHead('this is you', 'Restaurant profile', 'Everything here feeds your card on Gather. Changes are live in your preview instantly.', '<button class="btn y" data-ws="tab" data-tab="preview">See preview</button>')}
            <div class="h-two"><div class="h-panel"><h2>The basics</h2>${input('Restaurant name', 'name', p.name)}${input('One-line tagline', 'tagline', p.tagline)}
                <label class="field"><span>Your story</span><textarea class="in" rows="4" data-pf="description" placeholder="What makes your place special for a group of friends?">${esc(p.description)}</textarea></label>${window.GatherListingDraft?.markup(ws) || ''}
                <div class="field"><span>Price range</span><div class="h-chips">${priceChips}</div></div>${input('Required fee per person in JD (entry or cover charge, 0 if none)', 'mandatoryFeePerPerson', p.mandatoryFeePerPerson ?? 0, 'inputmode="decimal"')}</div>
            <div class="h-panel"><h2>Location and contact</h2><div class="setup-fields">${input('District or neighbourhood', 'area', p.area)}${input('City', 'city', p.city)}</div>${input('Street and building number', 'streetAddress', p.streetAddress, 'placeholder="e.g. Rainbow Street, building 13"')}${input('Landmark hint', 'landmark', p.landmark)}${input('Phone', 'phone', p.phone)}${input('Email', 'email', p.email)}
                ${GatherPartnerLocation.field(p, [], true)}</div></div>
            <div class="h-two"><div class="h-panel"><h2>Group capacity</h2><div class="h-cap">${[['Biggest group', 'maxGroup'], ['Smallest group', 'minGroup'], ['Total seats', 'seats']].map(f => `<label class="field"><span>${f[0]}</span><input class="in" type="number" min="1" data-cap="${f[1]}" value="${cap[f[1]]}"></label>`).join('')}</div>
                </div>
            <div class="h-panel"><div class="h-row-between"><h2>Opening hours</h2><button class="btn ghost small" data-ws="copy-hours">Copy Sunday to all open days</button></div>${hours}</div></div>`;
    };

    document.addEventListener('input', event => {
        const ws = HubStore.state.workspace, el = event.target;
        if (!ws || HubStore.state.wsTab !== 'profile') return;
        if (el.dataset.pf) ws.profile[el.dataset.pf] = el.value;
        if (el.dataset.cap) ws.profile.capacity[el.dataset.cap] = el.type === 'checkbox' ? el.checked : Math.max(1, parseInt(el.value, 10) || 1);
        if (el.dataset.hr) {
            const [index, field] = el.dataset.hr.split(':'), day = ws.profile.hours[index];
            if (field === 'open') { day.closed = !el.checked; if (day.closed) HubApi.hours(ws); WS.refresh(); } else day[field === 'roof' ? 'rooftopOpen' : field === 'from' ? 'open' : 'close'] = el.value;
        }
    });
    WS.actions.price = (target, ws) => { ws.profile.price = target.dataset.value; HubApi.profile(ws); WS.refresh(); };
    WS.actions['copy-hours'] = (target, ws) => { const first = ws.profile.hours[0]; ws.profile.hours.forEach(day => { if (!day.closed) { day.open = first.open; day.close = first.close; day.rooftopOpen = first.rooftopOpen || ''; } }); HubApi.hours(ws); WS.refresh(); HubShell.toast('Hours copied.'); };

    // ---------- Gallery ----------
    WS.sections.gallery = ws => {
        const tiles = ws.gallery.map((photo, index) => `<figure class="h-snap" style="--r:${[-3, 2, -1.5, 3][index % 4]}deg">${WS.photoTile(photo)}${photo.cover ? '<span class="chip but cover">★ Cover</span>' : ''}
            <figcaption><span class="hand">${esc(photo.caption || 'untitled')}</span><div class="h-mini">${photo.cover ? '' : `<button data-ws="photo-cover" data-id="${photo.id}">Make cover</button>`}<button data-ws="photo-edit" data-id="${photo.id}">Edit</button><button data-ws="photo-remove" data-id="${photo.id}">Remove</button></div></figcaption></figure>`).join('');
        return `${WS.sectionHead('show off', 'Photo gallery', 'Great photos get picked. Upload your own or choose a Gather scene. You need at least 3 to go live.', '<button class="btn" data-ws="photo-add">+ Add photo</button>')}
            ${ws.gallery.length ? `<div class="h-gallery">${tiles}</div>` : '<div class="h-empty"><span class="hand">so empty!</span><p>Add your first photo.</p></div>'}`;
    };
    const photoFields = [{ key: 'url', label: 'Upload a photo (optional)', type: 'file' }, { key: 'kind', label: 'Or choose a Gather scene', type: 'select', options: sceneOptions },
        { key: 'palette', label: 'Color mood', type: 'select', options: paletteOptions }, { key: 'caption', label: 'Caption', required: true, ph: 'Friday night at the terrace' }];
    WS.actions['photo-add'] = (target, ws) => HubUI.openForm({ title: 'Add a photo', hand: 'say cheese', fields: photoFields, values: { kind: 'table', palette: 'sunset' }, submitLabel: 'Add to gallery',
        onSave: v => HubApi.photo(ws, null, v, 'Photo added.') });
    WS.actions['photo-edit'] = (target, ws) => { const photo = ws.gallery.find(p => p.id === target.dataset.id);
        HubUI.openForm({ title: 'Edit photo', hand: 'make it better', fields: photoFields, values: photo, onSave: v => HubApi.photo(ws, photo.id, v, 'Photo updated.') }); };
    WS.actions['photo-remove'] = (target, ws) => HubUI.confirm({ title: 'Remove this photo?', message: 'It will disappear from your gallery and your Gather card.', yesLabel: 'Remove photo',
        onYes: () => HubApi.change(ws, 'gallery/' + target.dataset.id + '/remove', {}, 'Photo removed.') });
    WS.actions['photo-cover'] = (target, ws) => HubApi.change(ws, 'gallery/' + target.dataset.id + '/cover', {}, 'New cover photo set.');
})();
