// offers-and-requests.js
/* Group offers (ticket-style cards with computed Active / Scheduled / Expired status) and the Inquiries board. */
(() => {
    'use strict';
    const { esc } = HubVisuals, W = HubWS, WS = HubWorkspace, store = HubStore;
    const statusChip = { active: 'mint', scheduled: 'but', expired: 'coral' };

    WS.sections.offers = (ws, s) => {
        s.offerTab = s.offerTab || 'all';
        const withStatus = ws.offers.map(offer => ({ offer, status: W.offerStatus(offer) }));
        const count = name => withStatus.filter(o => name === 'all' || o.status === name).length;
        const tabs = ['all', 'active', 'scheduled', 'expired'].map(name => `<button class="h-pick-chip ${s.offerTab === name ? 'on' : ''}" data-ws="offer-tab" data-tab="${name}">${name[0].toUpperCase() + name.slice(1)} (${count(name)})</button>`).join('');
        const tickets = withStatus.filter(o => s.offerTab === 'all' || o.status === s.offerTab).map(({ offer, status }, index) => `<article class="h-ticket ${status}" style="--r:${[-1, 1, -.6][index % 3]}deg">
            <div class="h-stub"><b>${esc(W.offerLabel(offer))}</b></div>
            <div class="h-ticket-body"><div class="h-row-between"><h3>${esc(offer.title)}</h3><span class="chip ${statusChip[status]} sm">${status}</span></div><p>${esc(offer.desc)}</p>
            <small class="mut">${offer.start} → ${offer.end}</small>${WS.itemNote(offer)}<div class="h-mini"><button data-ws="offer-edit" data-id="${offer.id}">Edit</button>${status === 'expired' ? '' : `<button data-ws="offer-end" data-id="${offer.id}">End now</button>`}<button data-ws="offer-copy" data-id="${offer.id}">Duplicate</button><button data-ws="offer-delete" data-id="${offer.id}">Delete</button></div></div></article>`).join('');
        return `${WS.sectionHead('sweeten the deal', 'Group offers', 'Guests can see active offers and their terms when they open your listing.', '<button class="btn" data-ws="offer-add">+ New offer</button>')}
            <div class="h-chips">${tabs}</div><div class="h-tickets">${tickets || '<div class="h-empty"><span class="hand">no offers here</span><p>Create one to attract bigger groups.</p></div>'}</div>`;
    };

    function openOffer(ws, offer, draft) {
        const values = draft || (offer ? { ...offer, value: offer.kind === 'percent' ? offer.value : '' } : { kind: 'percent', value: 10, start: GatherProviders.offerDate(), end: GatherProviders.offerDate(30) });
        HubUI.openForm({ title: offer ? 'Edit offer' : 'New group offer', formClass: 'provider-offer-form', hand: 'make it irresistible', submitLabel: offer ? 'Save offer' : 'Publish offer', values, fields: [
            { key: 'title', label: 'Offer name', required: true, ph: 'Group feast' }, { key: 'desc', label: 'What do they get?', type: 'textarea', ph: 'Describe the deal' },
            { key: 'value', label: 'Percentage off', type: 'number', min: 1, step: 1, required: true },
            { key: 'mealId', label: 'Applies to', type: 'select', options: [['', 'Whole bill'], ...ws.menu.items.map(item => [item.id, item.name])] },
            { key: 'start', label: 'Starts', type: 'date', required: true }, { key: 'end', label: 'Ends', type: 'date', required: true }],
            onSave: v => {
                if (v.end < v.start) { HubShell.toast('The end date must be after the start date.'); return openOffer(ws, offer, v); }
                if (!Number.isInteger(v.value) || v.value < 1 || v.value > 100) { HubShell.toast('Enter a percentage from 1 to 100.'); return openOffer(ws, offer, v); }
                return HubApi.offer(ws, offer?.id, v);
            } });
    }
    const findOffer = (ws, target) => ws.offers.find(o => o.id === target.dataset.id);
    WS.actions['offer-tab'] = (target, ws, s) => { s.offerTab = target.dataset.tab; WS.refresh(); };
    WS.actions['offer-add'] = (target, ws) => openOffer(ws, null);
    WS.actions['offer-edit'] = (target, ws) => openOffer(ws, findOffer(ws, target));
    WS.actions['offer-end'] = (target, ws) => HubApi.change(ws, 'offers/' + target.dataset.id + '/end', {}, 'Offer ended.');
    WS.actions['offer-copy'] = (target, ws) => HubApi.change(ws, 'offers/' + target.dataset.id + '/copy', {}, 'Offer duplicated.');
    WS.actions['offer-delete'] = (target, ws) => { const o = findOffer(ws, target);
        HubUI.confirm({ title: `Delete “${o.title}”?`, message: 'Groups will no longer see this offer.', yesLabel: 'Delete offer', onYes: () => HubApi.change(ws, 'offers/' + o.id + '/delete', {}, 'Offer removed.') }); };

    // ---------- Inquiries board (shared by every provider kind; each kind may override columns, moves and head via kind.board) ----------
    const defaultBoard = {
        head: ['say hello', 'Group inquiries', 'Requests arrive with the group’s size and date already filled in from their Gather room.'],
        columns: [['New', 'fresh from planning rooms'], ['In progress', 'you are talking'], ['Confirmed', 'it is happening'], ['Declined', 'not this time']],
        meta: q => `${esc(q.date)}${q.time ? " · " + esc(q.time) : ""}${q.budget == null ? "" : ` · ${esc(q.budget)} JD total budget`}`
    };
    const boardFor = ws => ({ ...defaultBoard, ...(W.kind(ws).board || {}) });
    const reservationMoves = {
        New: [['inq-start', 'Start review', 'btn small'], ['inq-confirm', 'Confirm & reserve', 'btn small'], ['inq-decline', 'Decline', 'btn ghost small']],
        'In progress': [['inq-confirm', 'Confirm', 'btn small'], ['inq-decline', 'Decline', 'btn ghost small']],
        Confirmed: [['inq-reopen', 'Undo', 'btn ghost small']],
        Declined: []
    };
    for (const status of Object.keys(reservationMoves))
        reservationMoves[status].push(['inq-reply', 'Reply', 'btn ghost small']);
    WS.sections.inquiries = ws => {
        const b = boardFor(ws);
        const board = b.columns.map(([status, hint]) => { const list = ws.inquiries.filter(q => q.status === status);
            return `<section class="h-col"><header><h3>${status} <i>${list.length}</i></h3><small>${hint}</small></header>${list.map(q => `<article class="h-inq">
                <div class="h-row-between"><b>${esc(q.from)}</b><span class="chip sm">${q.size} ${b.unit || 'people'}</span></div><div class="hand">${esc(q.room)}</div><small class="mut">${b.meta(q)}</small>
                ${q.ref ? `<small class="h-ref">${esc(q.ref)}</small>` : ''}${q.plan ? `<div class="h-reply"><b>${esc(q.plan.occasion)}</b><br>${esc(q.plan.place)} · ${esc(q.plan.area || "")}<br>${q.plan.size} people</div>` : ''}<p>“${esc(q.note)}”</p>${q.replies.length ? `<div class="h-reply">↩ ${esc(q.replies[q.replies.length - 1])}</div>` : ''}${(q.messages || []).length ? `<div class="h-reply"><b>Latest group message</b><br>${esc(q.messages.at(-1))}</div>` : ''}${b.extra ? b.extra(q, ws) : ''}
                <div class="h-inq-actions">${((ws.readOnly || ws.type === 'events' ? {} : reservationMoves)[status] || []).filter(m=>q.plan?.intent!=='brief' || m[0]!=='inq-confirm').map(m => `<button class="${m[2]}" data-ws="${m[0]}" data-id="${q.id}">${m[1]}</button>`).join('')}</div></article>`).join('') || '<div class="h-col-empty">Nothing here</div>'}</section>`; }).join('');
        const heading = [b.head[0], b.head[1], ws.counts.requests + ' group requests'];
        return `${WS.sectionHead(...heading)}<div class="h-board">${board}</div>`;
    };
    const find = (ws, target) => ws.inquiries.find(q => q.id === target.dataset.id);
    WS.actions['inq-start'] = (target, ws) => HubApi.requestAction(ws, target.dataset.id, 'start', 'Request in progress.');
    WS.actions['inq-confirm'] = (target, ws) => HubApi.requestAction(ws, target.dataset.id, 'confirm', 'Request confirmed. The group can see the updated status.');
    // The reason is optional. The group reads it as the provider's reply.
    function openDecline(ws, inquiry, reason = '') {
        HubUI.openForm({ title: 'Decline this request?', hand: 'be kind', submitLabel: 'Decline request', values: { reason },
            fields: [{ key: 'reason', label: 'Reason for the group (optional)', type: 'textarea', max: 1000, ph: 'For example: we are fully booked that evening.' }],
            onSave: async values => {
                const saved = await HubApi.requestAction(ws, inquiry.id, 'decline', 'Request declined.', { reason: values.reason });
                // Refresh first: the group may have withdrawn the request. Offer the text again only while it is still open.
                if (saved || ws.readOnly) return;
                await HubApi.loadRequests(ws);
                const current = ws.inquiries.find(row => row.id === inquiry.id);
                if (current && ['New', 'In progress'].includes(current.status)) openDecline(ws, current, values.reason);
            } });
    }
    WS.actions['inq-decline'] = (target, ws) => openDecline(ws, find(ws, target));
    WS.actions['inq-reopen'] = (target, ws) => HubApi.requestAction(ws, target.dataset.id, 'undo', 'Confirmation undone.');
    async function openServerReply(ws, inquiry) {
        if (!inquiry) return;
        const url = '/api/requests/' + encodeURIComponent(inquiry.id) + '/messages';
        try {
            const response = await fetch(url, { headers: { Accept: 'application/json', 'X-Requested-With': 'XMLHttpRequest' } });
            if (!response.ok) throw new Error('Could not open this conversation.');
            const thread = await response.json();
            function replyForm(draft = '') {
                HubUI.openForm({ title: 'Reply to ' + inquiry.from, hand: 'be warm', submitLabel: 'Send reply',
                    values: { message: draft }, fields: [{ key: 'message', label: 'Your message', type: 'textarea', required: true }],
                    onSave: async values => {
                        try {
                            await gatherPost(url, { body: values.message });
                            if (ws.type === 'events') {
                                Object.assign(ws, await HubApi.load(ws.partnerId));
                                HubWorkspace.refresh();
                            } else await HubApi.loadRequests(ws);
                            HubShell.toast('Reply sent.');
                        } catch (error) {
                            replyForm(values.message);
                            HubShell.toast(error.message);
                        }
                    } });
                const field = document.querySelector('#modalHost textarea[name="message"]');
                if (!field) return;
                field.maxLength = 1000;
                const container = field.closest('.field');
                for (const message of thread.messages) {
                    const line = document.createElement('p');
                    line.className = 'h-reply';
                    line.textContent = (message.side === 'partner' ? 'You' : 'Group') + ' · ' + message.text;
                    container.before(line);
                }
            }
            replyForm();
            window.GatherMessages?.updateBell();
        } catch (error) { HubShell.toast(error.message); }
    }

    WS.actions['inq-reply'] = (target, ws) => openServerReply(ws, find(ws, target));
})();
