// workspace.js
/* The provider workspace shell: floating pill navigation, notices, and publish/unpublish.
   Tabs and checklist come from the provider kind (provider-kinds.js), so one shell serves all four provider types.
   Sections register themselves in HubWorkspace.sections as "tab" (shared) or "type.tab" (provider specific). */
(() => {
    'use strict';
    const { esc, art } = HubVisuals, store = HubStore, W = HubWS;
    const sections = {}, actions = {}, refresh = () => store.set({});

    const sectionHead = (hand, title, sub, actionHtml = '') => `<header class="h-ws-head"><div><div class="hand">${hand}</div><h1>${title}</h1><p>${sub}</p></div><div class="h-ws-actions">${actionHtml}</div></header>`;

    // A photo tile: either an uploaded image or Gather's generated art.
    function photoTile(photo, extraClass = '') {
        const [from, to] = W.palettes[photo.palette] || W.palettes.ocean;
        if (photo.url) return `<div class="h-art ${extraClass}" style="--g1:${from};--g2:${to};background-image:url(${photo.url});background-size:cover;background-position:center"></div>`;
        return art(photo.kind, from, to, extraClass);
    }

    // Account status from the admin (suspended) and notices the admin sent.
    function banners(ws) {
        const request = store.currentRequest(), out = [];
        if (ws.readOnly || request?.status === 'suspended') out.push(`<div class="h-banner bad" role="alert"><b>Your partner account is suspended.</b> Your listing is hidden from groups.${(ws.suspensionReason || request?.reason) ? ` Gather says: “${esc(ws.suspensionReason || request.reason)}”` : ''}</div>`);
        // Q12: unread notices share one banner, one line each, instead of a stack of yellow banners.
        const unread = (ws.notices || []).filter(n => !n.read);
        if (unread.length) out.push(`<div class="h-banner warn h-notices" role="status"><b>${unread.length === 1 ? 'Notice from Gather' : unread.length + ' notices from Gather'}</b>${unread.map(n => `<span class="h-notice"><span>${esc(n.text)}</span><button class="h-mini-x" data-ws="notice-read" data-id="${n.id}" aria-label="Dismiss notice">Got it</button></span>`).join('')}</div>`);
        const hidden = W.kind(ws).listings(ws).filter(l => !W.visible(l.item)).length;
        if (hidden) out.push(`<div class="h-banner warn" role="status">${hidden} of your listings ${hidden > 1 ? 'are' : 'is'} hidden by Gather moderation. Open the listing to see why and request a review.</div>`);
        return out.join('');
    }

    actions.tab = (target, ws, s) => { s.tourEdit = null; store.set({ wsTab: target.dataset.tab, enter: true }); if (target.dataset.tab === 'menu') HubApi.loadMenu(ws);
        if (ws.type !== 'events' && target.dataset.tab === 'inquiries') HubApi.loadRequests(ws); };
    actions['notice-read'] = (target, ws) => HubApi.change(ws, 'notices/' + target.dataset.id + '/read');
    actions.publish = (target, ws) => {
        if (ws.published) return HubApi.change(ws, 'unpublish', {}, 'Unpublished. You are back to draft.');
        if (ws.subscriptionState?.status !== 'active')
            return HubApi.change(ws, 'publish', {}, ws.profile.name + ' was published.');
        if (store.currentRequest()?.status === 'suspended') return HubShell.toast('Your account is suspended. Contact Gather to be reinstated.');
        const missing = ws.eventProfile ? [] : W.completion(ws).missing;
        if (missing.length) {
            return HubUI.info(`<div class="hand" style="font-size:24px;color:var(--tc)">almost there</div><h2>A few things before you go live</h2>
                <div class="h-tasks">${missing.map(item => `<button class="h-task" data-ws="tab" data-tab="${item.tab}"><i></i><span><b>${item.label}</b><small>${esc(item.hint)}</small></span><em>Fix</em></button>`).join('')}</div>`);
        }
        return HubApi.change(ws, 'publish', {}, ws.profile.name + ' was published.');
    };

    function render(s) {
        const ws = s.workspace, enter = s.enter; s.enter = false; // animate only when the section changes
        const k = W.kind(ws), type = HubData.types[ws.type], newCount = ws.inquiries.filter(q => q.status === 'New').length;
        if (s.wsTab === 'home') s.wsTab = 'profile';
        const tabs = ws.eventProfile ? [...HubEventProfile.tabs, ['inquiries', 'Event requests']] : k.tabs;
        const nav = tabs.map(([id, label]) => `<button class="${s.wsTab === id ? 'on' : ''}" data-ws="tab" data-tab="${id}" ${s.wsTab === id ? 'aria-current="page"' : ''}>${label}${id === 'inquiries' && newCount ? `<i>${newCount}</i>` : ''}</button>`).join('');
        const section = sections[ws.type + '.' + s.wsTab] || sections[s.wsTab] || sections[ws.type + '.profile'] || sections.profile;
        return `<div class="h-ws" data-kind="${ws.type}" style="--tc:${type.color};--tc2:${type.color2}"><nav class="h-ws-nav" aria-label="${type.name} workspace"><div class="partner-workspace-brand"><a class="h-brand" href="/pages/partners/partners.html?workspace=true"><span class="mark"><i></i><i></i><i></i></span>Gather</a><span>${HubVisuals.esc(ws.profile.name)}</span></div>
            <div class="h-ws-tabs">${nav}</div>
            ${window.GatherProviderHub.accountAction()}</nav>
            <main class="h-ws-main ${enter ? 'enter' : ''} ${s.wsTab === 'preview' ? 'workspace-listing-preview' : ''}">${banners(ws)}${section(ws, s)}</main></div>`;
    }

    document.addEventListener('click', event => {
        const target = event.target.closest('[data-ws]');
        if (!target || !store.state.workspace) return;
        if (store.state.workspace.readOnly && target.dataset.ws !== 'tab') return;
        actions[target.dataset.ws]?.(target, store.state.workspace, store.state);
    });
    window.HubWorkspace = { render, sections, actions, refresh, sectionHead, photoTile };
})();
