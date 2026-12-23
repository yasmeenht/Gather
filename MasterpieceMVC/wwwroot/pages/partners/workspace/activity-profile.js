// activity-profile.js
/* Profile for activity, guide and event workspaces: shared basics + contact, then a panel of kind-specific fields.
   Text fields write straight into ws.profile as you type (same idea as the restaurant profile). */
(() => {
    'use strict';
    const { esc } = HubVisuals, W = HubWS, WS = HubWorkspace;
    const input = (label, key, value, extra = '') => `<label class="field"><span>${label}</span><input class="in" data-pf="${key}" value="${esc(value)}" ${extra}></label>`;
    const chips = (ws, key, options, multi) => options.map(name => { const cur = ws.profile[key], on = multi ? cur.includes(name) : cur === name;
        return `<button type="button" class="h-pick-chip ${on ? 'on' : ''}" data-ws="pchip" data-key="${key}" data-multi="${multi ? 1 : ''}" data-value="${esc(name)}" aria-pressed="${on}">${esc(name)}</button>`; }).join('');

    // kind.profilePanel(ws) returns the third panel's inner html; kind.profileTitle names the section.
    function section(ws) {
        const p = ws.profile, k = W.kind(ws), type = HubData.types[ws.type];
        return `${WS.sectionHead('this is you', k.profileTitle, 'Everything here feeds your card on Gather. Changes are live in your preview instantly.', '<button class="btn y" data-ws="tab" data-tab="preview">See preview</button>')}
            <div class="h-two"><div class="h-panel"><h2>The basics</h2>${input(ws.type === 'guide' ? 'Public name' : 'Business name', 'name', p.name)}${input('One-line tagline', 'tagline', p.tagline)}
                <label class="field"><span>Your story</span><textarea class="in" rows="4" data-pf="description" placeholder="What makes you special for a group of friends?">${esc(p.description)}</textarea></label>${window.GatherListingDraft?.markup(ws) || ''}${ws.type === 'activity' ? input('Required fee per person in JD (entry or cover charge, 0 if none)', 'mandatoryFeePerPerson', p.mandatoryFeePerPerson ?? 0, 'inputmode="decimal"') : ''}</div>
            <div class="h-panel"><h2>Location and contact</h2>${ws.type === 'guide' ? input('City', 'city', p.city) + input('WhatsApp number', 'whatsapp', p.whatsapp, 'type="tel"') + input('Phone', 'phone', p.phone) + input('Email', 'email', p.email) : `<div class="setup-fields">${input('District or neighbourhood', 'area', p.area)}${input('City', 'city', p.city)}</div>${input('Street and building number', 'streetAddress', p.streetAddress, 'placeholder="e.g. Rainbow Street, building 13"')}${input('Meeting point or landmark', 'landmark', p.landmark)}${input('Phone', 'phone', p.phone)}${input('Email', 'email', p.email)}${GatherPartnerLocation.field(p, [], true)}`}</div></div>
            <div class="h-panel" style="margin-bottom:18px"><h2>${esc(k.profilePanelTitle)}</h2>${k.profilePanel(ws, { chips: (key, options, multi) => chips(ws, key, options, multi), input })}</div>`;
    }
    ['activity', 'guide', 'events'].forEach(type => { WS.sections[type + '.profile'] = section; });

    document.addEventListener('input', event => {
        const ws = HubStore.state.workspace, el = event.target;
        if (!ws || !['profile', 'about'].includes(HubStore.state.wsTab) || ws.type === 'restaurant') return;
        if (el.dataset.pf) ws.profile[el.dataset.pf] = el.type === 'number' ? Math.max(0, parseInt(el.value, 10) || 0) : el.value;
        if (el.dataset.hr) { const [index, field] = el.dataset.hr.split(':'), day = ws.profile.hours[index];
            if (field === 'open') { day.closed = !el.checked; if (day.closed) HubApi.hours(ws); WS.refresh(); } else day[field === 'from' ? 'open' : 'close'] = el.value; }
    });
    WS.actions.pchip = (target, ws) => { const { key, value, multi } = target.dataset;
        if (multi) { const list = ws.profile[key]; ws.profile[key] = list.includes(value) ? list.filter(x => x !== value) : [...list, value]; } else ws.profile[key] = value;
        HubApi.tags(ws, key);
        WS.refresh(); };
    WS.hoursPanel = ws => `<div class="h-hours">${ws.type === 'restaurant' ? '<p class="workspace-hours-help">Leave rooftop times blank on days you don’t offer rooftop seating.</p>' : ''}${ws.profile.hours.map((day, index) => `<div class="h-hour ${day.closed ? 'closed' : ''}"><b>${day.day}</b>
        <label class="h-consent"><input type="checkbox" data-hr="${index}:open" ${day.closed ? '' : 'checked'}> ${day.closed ? 'Closed' : 'Open'}</label>
        <input class="in" type="time" data-hr="${index}:from" value="${day.open}" ${day.closed ? 'disabled' : ''} aria-label="${day.day} opens"><span>to</span><input class="in" type="time" data-hr="${index}:to" value="${day.close}" ${day.closed ? 'disabled' : ''} aria-label="${day.day} closes">${ws.type === 'restaurant' ? `<label class="workspace-rooftop">Rooftop opens <input class="in" type="time" data-hr="${index}:roof" value="${esc(day.rooftopOpen || '')}" ${day.closed ? 'disabled' : ''}></label>` : ''}</div>`).join('')}</div>`;
})();
