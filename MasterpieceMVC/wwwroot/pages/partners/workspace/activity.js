// activity.js
/* Activity Provider workspace: activities, scheduled sessions with capacity and remaining spots,
   participation requests (confirming one holds seats on its session) and the preview card. Registers kind "activity". */
(() => {
    'use strict';
    const { esc } = HubVisuals, W = HubWS, WS = HubWorkspace, store = HubStore, jd = W.jd;
    const addDays = (iso, n) => { const d = new Date(iso + 'T12:00:00'); d.setDate(d.getDate() + n); return d.toISOString().slice(0, 10); };
    const when = s => `${W.dayLabel(s.date)} · ${s.time}`;
    const actName = (ws, id) => ws.activities.find(a => a.id === id)?.name || 'Removed activity';

    const upcoming = ws => ws.sessions.filter(s => s.status === 'open' && W.upcoming(s.date));
    const activeActs = ws => ws.activities.filter(a => a.status === 'active' && W.visible(a));
    W.kinds.activity = {
        tabs: [['profile', 'Profile'], ['gallery', 'Gallery'], ['activities', 'Activities'], ['sessions', 'Sessions'], ['inquiries', 'Requests']],
        completion: ws => W.finish([W.storyTask(ws), W.photoTask(ws),
            { id: 'activity', label: 'Add an activity', hint: `${activeActs(ws).length} active`, done: activeActs(ws).length >= 1, tab: 'activities', required: true },
            { id: 'capacity', label: 'Set group size', hint: `Hosts ${ws.profile.minGroup}–${ws.profile.maxGroup} people`, done: ws.profile.maxGroup > 0, tab: 'profile', required: false }]),
        listings: ws => ws.activities.map(a => ({ id: a.id, title: a.name, sub: `${a.category} · ${jd(a.price)} per person`, item: a, kind: 'Activity' })),
        board: { head: ['say hello', 'Participation requests', 'Groups ask for a session straight from their Gather room. Confirming a request holds its seats.'], unit: 'people',
            extra: (q, ws) => { const s = q.unitId && ws.sessions.find(x => x.id === q.unitId); return s ? `<small class="h-ref">${q.held ? 'Seats held · ' : ''}${W.left(s.capacity, s.booked)} of ${s.capacity} spots left</small>` : ''; } },
        profileTitle: 'Activity profile', profilePanelTitle: 'Your activity space',
        profilePanel: (ws, h) => `<label class="field"><span>Your activity type</span><input class="in" data-pf="category" value="${esc(ws.profile.category || '')}" placeholder="e.g. Bowling or climbing centre"></label>
            <div class="h-cap" style="max-width:420px">${h.input('Smallest group', 'minGroup', ws.profile.minGroup, 'type="number" min="1"')}${h.input('Biggest group', 'maxGroup', ws.profile.maxGroup, 'type="number" min="1"')}</div>
            <h3 style="margin:18px 0 10px">Opening hours</h3>${WS.hoursPanel(ws)}`,
    };

    // ---------- Activities ----------
    const nextSession = (ws, a) => upcoming(ws).filter(s => s.activityId === a.id).sort((x, y) => (x.date + x.time).localeCompare(y.date + y.time))[0];
    WS.sections['activity.activities'] = ws => {
        const cards = ws.activities.map(a => { const n = nextSession(ws, a), sp = n && W.fill(n.capacity, n.booked);
            return `<article class="h-dish ${a.status === 'paused' ? 'out' : ''}">${WS.photoTile(a.art)}<div class="h-dish-body"><div class="h-row-between"><h3>${esc(a.name)}</h3><b class="h-price">${jd(a.price)}</b></div>
            <p>${esc(a.desc)}</p><div class="h-tags"><span class="chip sm">${esc(a.category)}</span><span class="chip sm">${a.duration} min</span><span class="chip sm">${a.minGroup}–${a.maxGroup} people</span>${a.minAge ? `<span class="chip sm">${a.minAge}+</span>` : ''}${a.status === 'paused' ? '<span class="chip coral sm">Paused</span>' : ''}</div>
            <small class="mut">${n ? `Next: ${when(n)} · ` : 'No upcoming session · '}${n ? `<b>${sp[1]}</b>` : '<a href="#" data-ws="act-sessions" data-id="' + a.id + '">Schedule one</a>'}</small>${WS.itemNote(a)}
            <div class="h-mini"><button data-ws="act-edit" data-id="${a.id}">Edit</button><button data-ws="act-sessions" data-id="${a.id}">Sessions</button><button data-ws="act-pause" data-id="${a.id}">${a.status === 'paused' ? 'Resume' : 'Pause'}</button><button data-ws="act-delete" data-id="${a.id}">Delete</button></div></div></article>`; }).join('');
        return `${WS.sectionHead('what you offer', 'Activities', `${ws.activities.length} activities. Choose walk-in, request-based or scheduled visits for each activity.`, '<button class="btn" data-ws="act-add">+ Add activity</button>')}
            ${ws.activities.length ? `<div class="h-dishes">${cards}</div>` : '<div class="h-empty"><span class="hand">nothing yet</span><p>Describe your first activity and choose how people can visit.</p></div>'}`;
    };
    const act = (ws, t) => ws.activities.find(a => a.id === t.dataset.id);
    WS.actions['act-pause'] = (t, ws) => { const a = act(ws, t); return HubApi.change(ws, 'activities/' + a.id + '/' + (a.status === 'paused' ? 'resume' : 'pause')); };
    WS.actions['act-sessions'] = (t, ws, s) => { s.sessAct = t.dataset.id; s.sessFilter = 'upcoming'; store.set({ wsTab: 'sessions', enter: true }); };
    WS.actions['act-delete'] = (t, ws) => { const a = act(ws, t);
        HubUI.confirm({ title: `Delete ${a.name}?`, message: 'Its sessions are removed too.', yesLabel: 'Delete activity',
            onYes: () => HubApi.change(ws, 'activities/' + a.id + '/delete', {}, 'Activity removed.') }); };

    // ---------- Sessions ----------
    WS.sections['activity.sessions'] = (ws, s) => {
        s.sessFilter = s.sessFilter || 'upcoming'; s.sessAct = s.sessAct || 'all';
        const inFilter = x => s.sessFilter === 'all' || (s.sessFilter === 'upcoming' ? x.status === 'open' && W.upcoming(x.date) : s.sessFilter === 'past' ? x.date < W.TODAY : x.status === 'cancelled');
        const base = ws.sessions.filter(x => s.sessAct === 'all' || x.activityId === s.sessAct), shown = base.filter(inFilter).sort((a, b) => (a.date + a.time).localeCompare(b.date + b.time));
        const n = name => base.filter(x => name === 'all' || (name === 'upcoming' ? x.status === 'open' && W.upcoming(x.date) : name === 'past' ? x.date < W.TODAY : x.status === 'cancelled')).length;
        const chips = ['upcoming', 'past', 'cancelled', 'all'].map(name => `<button class="h-pick-chip ${s.sessFilter === name ? 'on' : ''}" data-ws="ses-filter" data-f="${name}">${name[0].toUpperCase() + name.slice(1)} (${n(name)})</button>`).join('');
        const select = `<label class="h-inline-select"><span class="sr">Filter by activity</span><select class="in" data-wsinput="sess-act" aria-label="Filter by activity"><option value="all">All activities</option>${ws.activities.map(a => `<option value="${a.id}" ${s.sessAct === a.id ? 'selected' : ''}>${esc(a.name)}</option>`).join('')}</select></label>`;
        const rows = shown.map(x => { const [c, label] = W.fill(x.capacity, x.booked), past = x.date < W.TODAY, off = x.status === 'cancelled';
            return `<article class="h-sess ${off || past ? 'off' : ''}"><div class="h-sess-when"><b>${W.dayLabel(x.date)}</b><span>${x.time}</span></div>
                <div class="h-sess-main"><b>${esc(actName(ws, x.activityId))}</b><small>${x.booked} of ${x.capacity} booked · ${W.left(x.capacity, x.booked)} remaining</small>${W.meter(x.capacity, x.booked)}</div>
                <div class="h-sess-state">${off ? '<span class="chip coral sm">Cancelled</span>' : past ? '<span class="chip sm">Past</span>' : `<span class="chip ${c} sm">${label}</span>`}</div>
                <div class="h-mini">${!off && !past ? `<button data-ws="ses-book" data-id="${x.id}">+ Booking</button>` : ''}<button data-ws="ses-edit" data-id="${x.id}">Edit</button>${off ? `<button data-ws="ses-reopen" data-id="${x.id}">Reopen</button>` : past ? '' : `<button data-ws="ses-cancel" data-id="${x.id}">Cancel</button>`}<button data-ws="ses-delete" data-id="${x.id}">Delete</button></div></article>`; }).join('');
        const totalLeft = upcoming(ws).reduce((sum, x) => sum + W.left(x.capacity, x.booked), 0);
        return `${WS.sectionHead('your calendar', 'Sessions', `${upcoming(ws).length} upcoming sessions with ${totalLeft} spots still open.`, '<button class="btn" data-ws="ses-add">+ Add session</button>')}
            <div class="h-toolbar"><div class="h-chips">${chips}</div>${select}</div><div class="h-rows">${rows || '<div class="h-empty"><span class="hand">quiet calendar</span><p>No sessions match. Add one so groups can book.</p></div>'}</div>`;
    };
    document.addEventListener('input', event => { if (event.target.dataset.wsinput === 'sess-act') { store.state.sessAct = event.target.value; WS.refresh(); document.querySelector('[data-wsinput="sess-act"]')?.focus(); } });
    WS.actions['ses-filter'] = (t, ws, s) => { s.sessFilter = t.dataset.f; WS.refresh(); };
    const sesFields = (ws, edit) => [{ key: 'activityId', label: 'Activity', type: 'select', options: ws.activities.map(a => [a.id, a.name]) }, { key: 'date', label: 'Date', type: 'date', required: true }, { key: 'time', label: 'Start time', type: 'time', required: true },
        { key: 'capacity', label: 'Capacity (people)', type: 'number', min: 1, required: true, err: 'At least 1 person' },
        ...(edit ? [{ key: 'booked', label: 'Seats already booked', type: 'number', min: 0, required: true, err: '0 or more' }] : [{ key: 'repeat', label: 'Repeat weekly: number of sessions', type: 'number', min: 1, required: true, err: 'At least 1' }])];
    function openSession(ws, session, draft) {
        if (!ws.activities.length) return HubShell.toast('Add an activity first, then schedule its sessions.');
        const s = store.state, values = draft || (session ? { ...session } : { activityId: s.sessAct !== 'all' && s.sessAct ? s.sessAct : ws.activities[0].id, date: addDays(W.TODAY, 1), time: '19:00', capacity: 16, repeat: 1 });
        HubUI.openForm({ title: session ? 'Edit session' : 'New session', hand: 'pick a time', fields: sesFields(ws, !!session), values, submitLabel: session ? 'Save session' : 'Add session', onSave: v => {
            if (!Number.isInteger(v.capacity) || (session && !Number.isInteger(v.booked))) { HubShell.toast('Capacity and bookings must be whole numbers.'); return openSession(ws, session, v); }
            return HubApi.session(ws, session, v); } });
    }
    const ses = (ws, t) => ws.sessions.find(x => x.id === t.dataset.id);
    WS.actions['ses-add'] = (t, ws) => openSession(ws, null);
    WS.actions['ses-edit'] = (t, ws) => openSession(ws, ses(ws, t));
    WS.actions['ses-reopen'] = (t, ws) => HubApi.change(ws, 'sessions/' + t.dataset.id + '/reopen', {}, 'Session reopened.');
    WS.actions['ses-cancel'] = (t, ws) => { const x = ses(ws, t);
        HubUI.confirm({ title: 'Cancel this session?', message: x.booked ? `${x.booked} seats are booked. Those groups will be told it is cancelled.` : 'No one has booked yet, so nobody is affected.', yesLabel: 'Cancel session', onYes: () => HubApi.change(ws, 'sessions/' + x.id + '/cancel', {}, 'Session cancelled.') }); };
    WS.actions['ses-delete'] = (t, ws) => { const x = ses(ws, t);
        if (x.booked > 0 && x.status === 'open' && W.upcoming(x.date)) return HubShell.toast('This session has bookings. Cancel it instead of deleting.');
        HubUI.confirm({ title: 'Delete this session?', message: 'It disappears from your calendar.', yesLabel: 'Delete', onYes: () => HubApi.change(ws, 'sessions/' + x.id + '/delete', {}, 'Session removed from the open calendar.') }); };
    WS.actions['ses-book'] = (t, ws) => { const x = ses(ws, t), l = W.left(x.capacity, x.booked);
        if (!l) return HubShell.toast('This session is full.');
        (function ask(values) { HubUI.openForm({ title: `Record a booking · ${when(x)}`, hand: `${l} spots left`, submitLabel: 'Add booking', values, fields: [{ key: 'name', label: 'Who booked? (walk-in or phone)', required: true, ph: 'Omar K.' }, { key: 'seats', label: 'Seats', type: 'number', min: 1, required: true, err: 'At least 1' }],
            onSave: v => { if (!Number.isInteger(v.seats) || v.seats > l) { HubShell.toast(`Only ${l} spot${l > 1 ? 's' : ''} left.`); return ask(v); } return HubApi.change(ws, 'sessions/' + x.id + '/bookings/add', { name: v.name, seats: v.seats }, 'Booking recorded.'); } }); })({ seats: 1 }); };
})();
