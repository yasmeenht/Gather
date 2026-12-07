/* Open the signed-in provider's existing workspace, without a demo-account dock. */
(() => {
    'use strict';

    function accountAction() {
        const id = HubStore.currentRequest()?.partnerId;
        const link = id ? '<a class="partner-signout" href="subscription.html?partner=' + encodeURIComponent(id) + '">Subscription</a>' : '';
        return '<div class="partner-account-tools">' + link + (window.gatherCurrentUser ? '<button class="partner-signout" type="button" data-provider-signout>Sign out</button>' : '') + '</div>';
    }

    document.addEventListener('click', event => {
        if (!event.target.closest('[data-provider-signout]')) return;
        window.gatherPost('/account/logout').then(() => { location.href = '/pages/partners/login.html'; })
            .catch(error => HubShell.toast(error.message));
    });
    document.addEventListener('change', event => {
        if (event.target.matches('[data-menu-category]')) HubStore.set({ menuCat: event.target.value });
        if (event.target.matches('.h-ws [data-hr]')) window.PartnersStore?.save();
    });
    let landingObserver;

    function animateLanding(hub) {
        landingObserver?.disconnect();
        if (matchMedia('(prefers-reduced-motion: reduce)').matches) return;

        const observer = new IntersectionObserver(entries => {
            for (const entry of entries) {
                if (!entry.isIntersecting || !entry.target.isConnected) continue;
                const card = entry.target;
                observer.unobserve(card);
                card.animate([
                    {translate: '0 12px'},
                    {translate: '0 0'}
                ], {duration: 420, easing: 'cubic-bezier(.2,.65,.25,1)'});
            }
        }, {rootMargin: '0px 0px 80px 0px'});
        landingObserver = observer;

        for (const card of hub.querySelectorAll('.partner-hero-copy,.partner-steps > li,.partner-tool-grid > article')) {
            observer.observe(card);
        }
    }

    window.GatherProviderHub = { accountAction, animateLanding };
})();

/* Details are shared by signup, account editing and the public listing. */
(() => {
    'use strict';
    const fields = {
        restaurant: [['cuisine', 'Cuisines', ['Levantine', 'Grill', 'Italian', 'Burgers', 'Seafood', 'Street food', 'Café & dessert']],
            ['dietary', 'Dietary options', ['Vegetarian options', 'Vegan', 'Gluten-free', 'Allergy requests']],
            ['atmosphere', 'Atmosphere', ['Quiet', 'Lively', 'Rooftop', 'Garden']],
            ['environment', 'Seating', ['Indoor', 'Outdoor']]],
        activity: [['environment', 'Setting', ['Indoor', 'Outdoor']], ['intensity', 'Intensity', ['Chill', 'Moderate', 'Intense']]],
        events: [['occasions', 'Occasion types', HubData.types.events.specifics.find(field => field.key === 'eventTypes').options]]
    };
    const escape = value => String(value ?? '').replace(/[&<>"']/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
    function markup(workspace) {
        if (workspace.type === 'guide') return '';
        const groups = fields[workspace.type] || [];
        const record = workspace.type === 'events' ? (workspace.service ||= {}) : workspace.profile;
        const extra = (workspace.profile.tags || []).filter(tag =>
            !groups.some(([key]) => [].concat(record[key] || []).includes(tag)));
        return '<section class="h-panel listing-preferences"><h2>' + (workspace.type === 'events' ? 'Occasions' : 'Listing tags') + '</h2><p class="mut">These details appear on your public profile.</p><div class="listing-preference-grid">' + groups.map(([key,label,options]) => {
            const tags = workspace.profile.tags || [];
            const legacy = {dietary: tags.filter(tag => /vegetarian|vegan|gluten|allerg/i.test(tag)),
                atmosphere: tags.filter(tag => /quiet|lively|rooftop|garden/i.test(tag)).map(tag => /quiet/i.test(tag) ? 'Quiet' : tag),
                environment: tags.filter(tag => /indoor|outdoor/i.test(tag)).map(tag => /outdoor/i.test(tag) ? 'Outdoor' : 'Indoor')};
            const selected = [].concat(record[key] || legacy[key] || []);
            return `<fieldset class="field" style="border:0;padding:0"><legend>${label}</legend><div class="h-tags">${[...new Set([...options, ...selected])].map(value => `<label class="chip"><input type="checkbox" data-listing-field="${key}" value="${escape(value)}" ${selected.includes(value)?'checked':''}> ${escape(value)}</label>`).join('')}</div></fieldset>`;
        }).join('') + '</div>' + (workspace.type === 'events' ? '' : '<div class="listing-extra-tags">' +
            extra.map(tag => '<span class="chip">' + escape(tag) + '</span>').join('') +
            '<button type="button" class="btn ghost small" data-ux="tags">Edit additional tags</button></div>') + '</section>';
    }
    window.GatherListingEditor = {markup};
    for (const type of ['restaurant','activity','events']) {
        const key = type === 'restaurant' ? 'profile' : type + '.profile';
        const render = HubWorkspace.sections[key];
        HubWorkspace.sections[key] = (workspace, state) => render(workspace, state) + markup(workspace);
    }
    document.addEventListener('change', event => {
        const field = event.target.dataset.listingField;
        const workspace = HubStore.state.workspace;
        if (!field || !workspace) return;
        const record = workspace.type === 'events' ? workspace.service : workspace.profile;
        record[field] = [...document.querySelectorAll(`[data-listing-field="${field}"]:checked`)].map(input => input.value);
        if (workspace.partnerId) HubApi.tags(workspace, field);
        const focusSelector = `[data-listing-field="${field}"]`;
        const index = Array.from(document.querySelectorAll(focusSelector)).indexOf(event.target);
        HubWorkspace.refresh();
        document.querySelectorAll(focusSelector)[index]?.focus({preventScroll: true});
    });
})();

/* Profile filters retain the existing fields and their shared live-edit handlers. */
(() => {
    let selected = 0;
    let providerId = '';
    for (const key of ['profile', 'activity.profile', 'guide.profile', 'events.profile']) {
        const render = HubWorkspace.sections[key];
        if (!render) continue;
        HubWorkspace.sections[key] = (workspace, state) => {
            if (providerId !== state.wsId) { selected = 0; providerId = state.wsId; }
            const content = document.createElement('div');
            content.innerHTML = render(workspace, state);
            const panels = [...content.querySelectorAll('.h-panel')];
            if (panels.length < 2) return content.innerHTML;
            selected = Math.min(selected, panels.length - 1);
            const controls = document.createElement('nav');
            controls.className = 'profile-steps';
            controls.setAttribute('aria-label', 'Profile sections');
            const layout = document.createElement('div');
            layout.className = 'provider-profile-layout';
            const activePanels = document.createElement('div');
            activePanels.className = 'provider-profile-panels';
            controls.innerHTML = panels.map((panel, index) => {
                const title = panel.querySelector('h2,h3')?.textContent || 'More details';
                panel.hidden = selected !== index;
                panel.id = 'profile-section-' + index;
                return `<button type="button" data-profile-section="${index}" aria-controls="${panel.id}" aria-pressed="${selected === index}">${HubVisuals.esc(title)}</button>`;
            }).join('');
            content.querySelector('.h-two,.h-panel')?.before(layout);
            layout.append(controls, activePanels);
            activePanels.append(...panels);
            for (const group of content.querySelectorAll('.h-two')) {
                if (!group.children.length) group.remove();
            }
            return content.innerHTML;
        };
    }
    document.addEventListener('click', event => {
        const button = event.target.closest('[data-profile-section]');
        if (!button) return;
        selected = Number(button.dataset.profileSection);
        const layout = button.closest('.provider-profile-layout');
        for (const control of layout.querySelectorAll('[data-profile-section]')) {
            const active = control === button;
            control.setAttribute('aria-pressed', String(active));
            const panel = document.getElementById(control.getAttribute('aria-controls'));
            panel.hidden = !active;
            if (active && !matchMedia('(prefers-reduced-motion: reduce)').matches) {
                panel.animate([{opacity: .75}, {opacity: 1}], {duration: 180, easing: 'ease-out'});
            }
        }
    });
})();

/* Specific guide places and submitted event quotes use the existing shared inbox. */
(() => {
    const workspaceUI = HubWorkspace;
    const escape = HubVisuals.esc;
    function serviceField(label, key, value, multiline = false) {
        return `<label class="field"><span>${label}</span>${multiline ?
            `<textarea class="in" rows="3" data-service="${key}">${escape(value || '')}</textarea>` :
            `<input class="in" data-service="${key}" value="${escape(value || '')}">`}</label>`;
    }
    const guideDestinations = [...new Set(GatherProviders.samples.filter(provider => provider.destination).map(provider => provider.name))].sort();
    const destinationsFor = workspace => workspace.partnerId
        ? workspace.destinations.map(place => [String(place.id), place.name])
        : guideDestinations.map(name => [name, name]);
    workspaceUI.guideDetails = workspace => {
        const panel = HubWS.kinds.guide.profilePanel(workspace, {
            input: (label, key, value, extra = '') => `<label class="field"><span>${label}</span><input class="in" data-pf="${key}" value="${escape(value)}" ${extra}></label>`
        });
        return `<section class="h-panel listing-preferences"><h2>Languages and experience</h2>${panel}</section>`;
    };
    workspaceUI.sections['guide.services'] = workspace => {
        workspace.service ||= {};
        workspace.service.places ||= [];
        return `<section class="h-panel guide-destinations"><div class="h-row-between"><div><h2>Places I guide</h2><p class="mut">Select a destination to set its rate. Travelers will find you on matching plans.</p></div><button class="btn small" data-guide-place-add>Add a place</button></div>
            <div class="guide-destination-options">${destinationsFor(workspace).map(([id, name]) => {
                const selected = workspace.service.places.some(place => workspace.partnerId ? String(place.placeId) === id : place.name === name);
                return `<button type="button" class="h-pick-chip ${selected ? 'on' : ''}" aria-pressed="${selected}" data-guide-destination="${escape(id)}">${selected ? '✓ ' : ''}${escape(name)}</button>`;
            }).join('')}</div>
            <div class="guide-editor-list">${workspace.service.places.map(entry => `<article class="guide-editor-place"><div><h3>${escape(entry.name)}</h3><p>${escape(GatherProviders.guideRate(entry))}${entry.duration ? ' · ' + escape(entry.duration) + ' hours' : ''}</p><p class="mut">${escape(entry.notes || '')}</p>${entry.offer ? `<p class="guide-offer-note">${escape(entry.offer)}</p>` : ''}</div><div class="h-mini"><button data-guide-place-edit="${escape(entry.id)}">Edit</button><button data-guide-place-remove="${escape(entry.id)}">Remove</button></div></article>`).join('') || '<p class="mut mt24">Select a place to add your first guiding rate.</p>'}</div></section>
            <section class="h-panel"><h2>What it is like to explore with me</h2>${serviceField('Your approach', 'scope', workspace.service.scope, true)}${serviceField('Availability and notice', 'availability', workspace.service.availability)}<p class="mut">Languages and experience are editable in Profile. Prices and duration belong to each listed place.</p></section>`;
    };
    const guideCompletion = HubWS.kinds.guide.completion;
    HubWS.kinds.guide.completion = workspace => {
        const completion = guideCompletion(workspace);
        const service = completion.items.find(item => item.id === 'service');
        if (service) {
            service.done = Boolean(workspace.service?.places?.length);
            service.label = 'List the places you guide';
            service.hint = 'Add at least one specific destination';
        }
        return HubWS.finish(completion.items);
    };
    workspaceUI.sections['events.services'] = workspace => `<section class="h-panel"><h2>Your event planning service</h2><p class="mut">Every new event request arrives in Event briefs. Submit your own total price and what it includes. Groups compare up to three offers before voting.</p>${serviceField('What you can arrange', 'scope', workspace.service?.scope, true)}${serviceField('Availability and notice', 'availability', workspace.service?.availability)}</section>`;

    function editPlace(workspace, entry, selectedName) {
        const destinations = destinationsFor(workspace);
        const selected = workspace.partnerId && entry ? String(entry.placeId) : entry?.name;
        if (entry?.name && !destinations.some(([id]) => id === selected)) destinations.push([selected, entry.name]);
        HubUI.openForm({title: entry ? 'Edit guided place' : 'Add a place you guide', submitLabel: 'Save place',
            values: entry ? {...entry, name: selected, rateUnit: entry.rateUnit || 'group'} : {name: selectedName || destinations[0]?.[0], rateUnit: 'session'},
            fields: [{key: 'name', label: 'Tourist place', type: 'select', options: destinations},
                {key: 'price', label: 'Rate in JOD', type: 'number', min: 0.5, step: 0.5, required: true},
                {key: 'rateUnit', label: 'Rate is per', type: 'select', options: entry && !['hour', 'session'].includes(entry.rateUnit) ?
                    [['group', 'Group (existing rate)'], ['hour', 'Hour'], ['session', 'Session']] : [['hour', 'Hour'], ['session', 'Session']]},
                {key: 'duration', label: 'Typical duration (hours, optional)', type: 'number', min: 0.5, step: 0.5},
                {key: 'notes', label: 'What is included? (optional)', type: 'textarea', ph: 'Walking tour, heritage sites, accessibility…'},
                {key: 'offer', label: 'Offer for this destination (optional)', ph: 'e.g. Include a short neighborhood walk'}],
            onSave: values => {
                if (workspace.partnerId) return HubApi.change(workspace, entry ? 'guide-places/' + entry.id + '/edit' : 'guide-places/add', {
                    placeId: Number(values.name), price: values.price, rateUnit: values.rateUnit, duration: Number.isFinite(values.duration) ? values.duration : null,
                    notes: values.notes, offer: values.offer
                }, 'Place saved to your public guide listing.');
                const duplicate = workspace.service.places.some(place => place.id !== entry?.id && place.name === values.name);
                if (duplicate) return HubShell.toast('This place is already listed. Edit its existing entry.');
                if (entry) Object.assign(entry, values);
                else workspace.service.places.push({id: HubWS.uid('place'), ...values});
                workspaceUI.refresh();
                HubShell.toast('Place saved to your public guide listing.');
            }});
    }
    document.addEventListener('click', event => {
        const workspace = HubStore.state.workspace;
        if (!workspace || workspace.type !== 'guide' || workspace.readOnly) return;
        const destination = event.target.closest('[data-guide-destination]');
        if (destination) {
            const name = destination.dataset.guideDestination;
            return editPlace(workspace, workspace.service.places.find(place => workspace.partnerId ? String(place.placeId) === name : place.name === name), name);
        }
        if (event.target.closest('[data-guide-place-add]')) return editPlace(workspace);
        const edit = event.target.closest('[data-guide-place-edit]');
        if (edit) return editPlace(workspace, workspace.service.places.find(place => place.id === edit.dataset.guidePlaceEdit));
        const remove = event.target.closest('[data-guide-place-remove]');
        if (remove) {
            if (workspace.partnerId) return HubApi.change(workspace, 'guide-places/' + remove.dataset.guidePlaceRemove + '/remove');
            workspace.service.places = workspace.service.places.filter(place => place.id !== remove.dataset.guidePlaceRemove);
            workspaceUI.refresh();
        }
    });

    const eventBoard = HubWS.kinds.events.board;
    eventBoard.moves = {
        New: [['event-quote', 'Send an offer', 'btn small'], ['inq-reply', 'Reply', 'btn ghost small'], ['inq-decline', 'Decline', 'btn ghost small']],
        'In progress': [['event-quote', 'Update offer', 'btn small'], ['inq-confirm', 'Confirm reservation', 'btn small'], ['inq-reply', 'Reply', 'btn ghost small'], ['inq-decline', 'Decline', 'btn ghost small']],
        Confirmed: [['inq-reply', 'Reply', 'btn ghost small']],
        Declined: [['inq-reopen', 'Reopen', 'btn ghost small']]
    };
    eventBoard.extra = request => request.quote ? `<div class="h-reply"><b>Your offer · ${request.quote.total} JD total</b><p>${escape(request.quote.includes)}</p></div>` : '';
    function openOfferBoard(workspace, request) {
        if (workspace.readOnly) return;
        const packages = workspace.eventProfile.packages.filter(item => !item.isHidden);
        const features = workspace.eventProfile.features.filter(item => !item.isHidden);
        if (!packages.length) return HubShell.toast('Add a visible package before sending an offer.');
        const current = request.quote?.lines || [];
        const packId = current.find(line => line.kind === 'package')?.sourceId;
        const rows = [{ kind: 'package', sourceId: packages.some(item => item.id === packId) ? packId : packages[0].id,
            quantity: 1, note: '' }, ...current.filter(line => line.kind === 'feature' &&
                features.some(item => item.id === line.sourceId)).map(({kind, sourceId, quantity, note}) =>
                    ({kind, sourceId, quantity, note: note || ''}))];
        if (rows[0].sourceId === packId) {
            const active = current.find(line => line.kind === 'package');
            rows[0].quantity = active.quantity;
            rows[0].note = active.note || '';
        }

        HubUI.info(`<h2>Offer for ${escape(request.room)}</h2><p class="mut">One package for ${request.size} guests. Add optional features below.</p>
            <form data-event-offer-board><label class="field mt16"><span>Package</span><select class="in" name="package">
                ${packages.map(item => `<option value="${item.id}"${item.id === rows[0].sourceId ? ' selected' : ''}>${escape(item.title)} · ${item.price} JD</option>`).join('')}
            </select></label>
            <div class="h-tags mt16">${features.map(item => `<button type="button" class="btn ghost small" draggable="true"
                data-extra-id="${item.id}">Add ${escape(item.name)} · ${item.price} JD ${item.unit === 'per_guest' ? '/ guest' : '/ event'}</button>`).join('')}</div>
            <div class="h-panel mt16" data-offer-lines aria-label="Offer lines"></div>
            <p class="mt16"><strong data-offer-total></strong></p><p role="alert" data-offer-board-error></p>
            <button type="submit" class="btn mt16">Send offer</button></form>`);
        const board = document.querySelector('[data-event-offer-board]');
        const list = board.querySelector('[data-offer-lines]');
        const source = line => (line.kind === 'package' ? packages : features).find(item => item.id === line.sourceId);
        const updateTotal = () => {
            const subtotal = rows.reduce((sum, line) => {
                const item = source(line);
                return sum + item.price * line.quantity * (item.unit === 'per_guest' ? request.size : 1);
            }, 0);
            board.querySelector('[data-offer-total]').textContent = 'Estimated total · ' + subtotal.toFixed(2) + ' JD';
        };
        const renderLines = () => {
            list.innerHTML = rows.map((line, index) => {
                const item = source(line);
                return `<div class="h-reply" data-line="${index}"><strong>${escape(item.title || item.name)}</strong>
                    <label class="field"><span>Quantity</span><input class="in" required type="number" min="1" max="32767" step="1" name="quantity" value="${line.quantity}"></label>
                    <label class="field"><span>Line note (optional)</span><input class="in" maxlength="200" name="note" value="${escape(line.note)}"></label>
                    ${index ? '<button type="button" class="btn ghost small" data-remove-extra>Remove</button>' : ''}</div>`;
            }).join('');
            updateTotal();
        };
        const add = id => {
            if (!features.some(item => item.id === id)) return;
            const previous = rows.find(line => line.kind === 'feature' && line.sourceId === id);
            if (previous) previous.quantity = Math.min(32767, previous.quantity + 1);
            else rows.push({kind:'feature', sourceId:id, quantity:1, note:''});
            renderLines();
        };
        board.addEventListener('click', event => {
            const extra = event.target.closest('[data-extra-id]');
            if (extra) add(Number(extra.dataset.extraId));
            const remove = event.target.closest('[data-remove-extra]');
            if (remove) { rows.splice(Number(remove.closest('[data-line]').dataset.line), 1); renderLines(); }
        });
        board.addEventListener('dragstart', event => {
            const extra = event.target.closest('[data-extra-id]');
            if (extra) event.dataTransfer.setData('text/plain', extra.dataset.extraId);
        });
        list.addEventListener('dragover', event => event.preventDefault());
        list.addEventListener('drop', event => {
            event.preventDefault();
            add(Number(event.dataTransfer.getData('text/plain')));
        });
        board.addEventListener('input', event => {
            const line = event.target.closest('[data-line]');
            if (!line) return;
            const target = rows[Number(line.dataset.line)];
            if (event.target.name === 'quantity') { target.quantity = event.target.valueAsNumber || 0; updateTotal(); }
            if (event.target.name === 'note') target.note = event.target.value;
        });
        board.elements.package.addEventListener('change', () => {
            rows[0].sourceId = Number(board.elements.package.value);
            renderLines();
        });
        board.addEventListener('submit', async event => {
            event.preventDefault();
            const button = board.querySelector('[type="submit"]');
            if (button.disabled) return;
            button.disabled = true;
            try {
                if (await HubApi.change(workspace, 'requests/' + request.id + '/offer', {lines:rows}, 'Offer sent.'))
                    board.closest('.h-modal')?.querySelector('[data-ui="close"]')?.click();
                else board.querySelector('[data-offer-board-error]').textContent = 'The offer could not be saved. Check the message and try again.';
            } finally { button.disabled = false; }
        });
        renderLines();
    }


    workspaceUI.actions['event-quote'] = (button, workspace) => {
        const request = workspace.inquiries.find(item => item.id === button.dataset.id);
        if (!request || request.plan?.intent !== 'brief') return HubShell.toast('This offer has already moved to a reservation.');
        if (workspace.partnerId) return openOfferBoard(workspace, request);
        const rooms = JSON.parse(GatherPreviewState.getItem('gather.rooms.created.v1') || '{"rooms":[]}').rooms;
        const room = rooms.find(item => item.id === request.roomId);
        if (room && ['vote','final','done'].includes(room.stage)) return HubShell.toast('Voting has started. The submitted prices are now fixed for this plan.');
        HubUI.openForm({title: 'Your offer for ' + request.room, submitLabel: 'Send offer',
            values: request.quote || {total: '', includes: ''},
            fields: [{key: 'total', label: 'Total event price (JD)', type: 'number', min: 1, step: 0.5, required: true},
                {key: 'includes', label: 'What this price includes', type: 'textarea', required: true, ph: 'Describe the setup and services included in your total price'}],
            onSave: values => {
                if (!Number.isFinite(values.total) || values.total <= 0 || !values.includes.trim()) return HubShell.toast('Enter a price and what it includes.');
                request.quote = {total: values.total, includes: values.includes.trim(), date: request.date, at: Date.now()};
                request.offerReady = true;
                request.status = 'In progress';
                const text = `Offer: ${values.total} JD total for ${request.date}. Includes: ${values.includes.trim()}`;
                request.replies.push(text);
                (request.timeline ||= []).push({from: 'provider', text, at: Date.now()});
                workspaceUI.refresh();
                HubShell.toast('Offer sent. It can now appear in the group’s shortlist.');
            }});
    };
})();

/* Event managers review the short brief, then price it; accepted offers can be confirmed. */
(() => {
    const escape = HubVisuals.esc;
    HubWorkspace.sections['events.inquiries'] = workspace => {
        const cards = workspace.inquiries.map(request => {
            const brief = request.plan?.intent === 'brief';
            const active = !['Confirmed', 'Declined'].includes(request.status);
            const actions = [];
            if (active && brief && !workspace.readOnly) actions.push(['event-quote', request.quote ? 'Update offer' : 'Send an offer', 'btn small']);
            if (active && !brief && !workspace.partnerId) actions.push(['inq-confirm', 'Confirm reservation', 'btn small']);
            if (request.status !== 'Declined' && !workspace.readOnly) actions.push(['inq-reply', 'Reply', 'btn ghost small']);
            if (active && !workspace.partnerId) actions.push(['inq-decline', 'Decline', 'btn ghost small']);
            if (request.status === 'Declined' && !workspace.partnerId) actions.push(['inq-reopen', 'Reopen', 'btn ghost small']);
            return `<article class="h-panel event-manager-request"><div class="h-row-between"><div><h2>${escape(request.room)}</h2><p class="mut">${escape(request.from)} · ${escape(request.plan?.occasion || 'Event')}</p></div><span class="chip sm ${request.status === 'Confirmed' ? 'mint' : 'lil'}">${brief && request.quote ? 'Offer sent' : !brief && active ? 'Reservation requested' : escape(request.status)}</span></div>
                <div class="event-brief-facts"><span>${escape(request.date)}</span><span>${request.budget} JD total budget</span><span>${request.size} guests</span></div>
                ${request.quote ? `<div class="h-reply"><b>Your offer · ${request.quote.total} JD total</b><p>${escape(request.quote.includes)}</p></div>` : '<p class="mut">Review the date and send a total price with what it includes.</p>'}
                ${request.messages?.length ? `<div class="h-reply"><b>Latest group message</b><p>${escape(request.messages.at(-1))}</p></div>` : ''}
                <div class="h-inq-actions mt24">${actions.map(([action,label,classes]) => `<button class="${classes}" data-ws="${action}" data-id="${escape(request.id)}">${label}</button>`).join('')}</div></article>`;
        }).join('');
        return HubWorkspace.sectionHead('your requests', 'Event requests', 'Groups share an event, date and budget. Send your price; their shortlist is built from submitted offers.') +
            `<div class="event-manager-requests">${cards || '<div class="h-panel"><h2>No requests yet</h2><p class="mut">New event requests will appear here when your listing is published.</p></div>'}</div>`;
    };
})();

(() => {
    HubWS.kinds.events.completion = workspace => HubWS.finish([
        HubWS.storyTask(workspace), HubWS.photoTask(workspace),
        {id:'service', label:'Describe your event service', hint:'Scope and availability',
            done:Boolean(workspace.service?.scope?.trim() && workspace.service?.availability?.trim()), tab:'services', required:true}
    ]);
    HubWS.kinds.guide.listings = workspace => (workspace.service?.places || []).map(place =>
        ({id:place.id, title:place.name, sub:GatherProviders.guideRate(place), item:workspace.partnerId ? place : workspace.service, kind:'Guided place'}));
})();
HubWS.kinds.events.tabs = HubWS.kinds.events.tabs.map(([key, label]) => [key, key === 'inquiries' ? 'Event requests' : label]);

/* A listing is public only during an active subscription. Admins activate it. */
(() => {
    const escape = HubVisuals.esc;
    const page = workspace => workspace.publishGate?.subscriptionUrl ||
        'subscription.html?partner=' + encodeURIComponent(workspace.partnerId || HubStore.state.wsId);
    const stateOf = workspace => workspace.subscriptionState || GatherProviders.subscriptions.state(workspace);

    function banner(workspace) {
        const state = stateOf(workspace);
        const blocked = workspace.publishGateError || (state.status !== 'active' && workspace.publishGate?.message);
        if (!blocked && state.status === 'active' && (state.daysLeft > 7 || state.pending)) return '';
        const text = blocked ? '<b>' + escape(blocked) + '</b>' : {
            none: '<b>Activate your subscription to go live.</b> Your first month is free.',
            pending: '<b>Your subscription is waiting for Gather.</b> You can publish once it is active.',
            active: '<b>Your subscription ends in ' + state.daysLeft + (state.daysLeft === 1 ? ' day.' : ' days.') + '</b> Renew to stay visible.',
            expired: '<b>Your subscription has ended.</b> Your listing is hidden, and nothing was deleted.',
            rejected: '<b>Your subscription request was not accepted.</b> ' + escape(state.last?.reason || '')
        }[state.status];
        return '<div class="h-banner ' + (['expired', 'rejected'].includes(state.status) ? 'bad' : 'warn') + '" role="status"><span>' + text + '</span><a class="btn small" href="' + page(workspace) + '">Subscription</a></div>';
    }

    const render = HubWorkspace.render;
    HubWorkspace.render = state => render(state).replace(/<main class="h-ws-main[^"]*">/, match => match + banner(state.workspace));

    const publish = HubWorkspace.actions.publish;
    HubWorkspace.actions.publish = (target, workspace, state) => {
        if (workspace.partnerId || workspace.published || stateOf(workspace).status === 'active') return publish(target, workspace, state);
        HubUI.info('<div class="hand" style="font-size:24px;color:var(--tc)">one more step</div><h2>Activate your subscription</h2><p class="mut">Groups can see your listing once your subscription is active. You can keep editing everything until then.</p><a class="btn mt24" href="' + page(workspace) + '">Choose a plan</a>');
    };

    const isLive = HubWS.isLive;
    HubWS.isLive = (state, listing) => isLive(state, listing) && GatherProviders.hasSubscription(listing.wsId, state.workspaces[listing.wsId]);
    // Partners pay one subscription, so paid promotion of single listings is off for now.
    HubWorkspace.promoMini = () => '';
})();
