/* Offers and replies use the existing Gather cards and buttons. State is temporary. */
(() => {
    'use strict';
    if (window.GatherMessages) return;
    const root = new URL('../', document.currentScript.src);
    const memory = window.GatherPreviewState;
    const key = 'gather.partners.v1';
    const escape = value => String(value ?? '').replace(/[&<>"']/g, char => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[char]));
    const roomId = new URLSearchParams(location.search).get('room') || '';
    let selected = '';

    function state() {
        try { return JSON.parse(memory.getItem(key)) || {requests:[],workspaces:{}}; }
        catch { return {requests:[],workspaces:{}}; }
    }

    function threads(id = roomId) {
        const saved = state(), result = new Map();
        for (const provider of saved.requests) {
            const workspace = saved.workspaces[provider.id];
            for (const inquiry of workspace?.inquiries || []) {
                if (!inquiry.roomId || id && inquiry.roomId !== id) continue;
                const identity = provider.id + ':' + inquiry.roomId;
                const existing = result.get(identity);
                if (existing) {
                    existing.request.replies = [...(inquiry.replies || []),...existing.request.replies];
                    existing.request.timeline = [...(inquiry.timeline || []),...existing.request.timeline];
                } else result.set(identity,{id:identity,providerId:provider.id,name:workspace.profile.name,request:structuredClone(inquiry)});
            }
        }
        return [...result.values()];
    }

    function href(id = roomId) {
        return new URL('pages/messages/messages.html' + (id ? '?room='+encodeURIComponent(id) : ''),root).href;
    }

    function link(id) {
        return `<a class="provider-open" href="${href(id)}">Offers & replies ${threads(id).length ? '· '+threads(id).length : ''} →</a>`;
    }

    function card(room) {
        if (room.stage !== 'final' && !threads(room.id).length) return '';
        return `<div class="card flat rv"><div class="row sp w"><h3>Offers & replies</h3><span class="chip sm mint">${threads(room.id).length} conversations</span></div><p class="sm mut mt16">Your brief, provider offers and replies stay with this plan.</p><a class="btn s w mt16" href="${href(room.id)}">Open conversations →</a></div>`;
    }

    function messageList(thread) {
        const request = thread.request;
        const timeline = [...(request.timeline || [])];
        const old = (request.replies || []).filter(reply => !timeline.some(message => message.from === 'provider' && message.text === reply));
        const all = [...old.map(text=>({from:'provider',text,at:0})),...timeline.sort((a,b)=>a.at-b.at)];
        return all.map(message=>`<div class="card ${message.from==='me'?'lil':'mint'} mt16" style="box-shadow:none;padding:18px;max-width:92%;${message.from==='me'?'margin-left:auto':''}"><span class="cap" style="font-size:10px">${message.from==='me'?'You':escape(thread.name)}</span><p class="sm mt8" style="white-space:pre-wrap">${escape(message.text)}</p></div>`).join('') || '<p class="sm mut mt24">Your request is sent. The provider’s reply will appear here.</p>';
    }

    function render() {
        const all = threads();
        const current = all.find(thread=>thread.id===selected) || all[0];
        if (current) selected=current.id;
        const content = document.querySelector('#app');
        content.innerHTML = `<div class="page wrap"><div class="row sp w"><a class="chip" href="${roomId?new URL('pages/room/room.html?room='+encodeURIComponent(roomId),root).href:new URL('pages/rooms/rooms.html',root).href}">← ${roomId?'Your room':'Rooms'}</a><span class="chip sm lil">Your conversations</span></div><h1 class="mt24" style="font-size:clamp(2rem,4vw,3.4rem)">Your conversations</h1><p class="mut mt16" style="max-width:58ch">Offers, reservation updates and provider replies arrive here, with the plan they belong to.</p>
            ${current?`<div class="grid mt32" style="grid-template-columns:minmax(220px,.8fr) minmax(0,2fr);gap:24px" data-message-layout><aside class="card" style="padding:18px"><h3>Inbox</h3><div class="col mt24" style="gap:10px">${all.map(thread=>`<button class="btn s ${thread.id===selected?'':'w'}" style="text-align:left;justify-content:flex-start;white-space:normal" data-conversation="${escape(thread.id)}">${escape(thread.name)}<br><small>${escape(thread.request.room)}</small></button>`).join('')}</div></aside>
            <section class="card" style="padding:28px;min-width:0"><div class="row sp w g16"><div><h3>${escape(current.name)}</h3><p class="sm mut mt8">${escape(current.request.room)}</p></div><span class="chip sm mint">${current.request.offerReady?'Offer received':escape(current.request.status)}</span></div>
            <div class="card lil mt24" style="box-shadow:none;padding:18px"><span class="cap" style="font-size:10px">The attached plan</span><p class="sm mt8"><b>${escape(current.request.plan?.occasion || '')}</b> · ${escape(current.request.plan?.place || current.request.room)}<br>${escape(current.request.date)} · ${escape(current.request.time || '')} · ${current.request.size} people<br>${current.request.budget} JD total budget</p>${current.request.note?`<p class="sm mt8">${escape(current.request.note)}</p>`:''}</div>
            ${messageList(current)}<form class="mt24" data-plan-reply="${escape(current.id)}"><label class="field"><span>Reply about this plan</span><textarea class="in" name="message" rows="3" required maxlength="1500" placeholder="Ask about the details…" style="width:100%;resize:vertical"></textarea></label><button class="btn mt16" type="submit">Send reply →</button></form></section></div>`:
            `<div class="card mt32"><h3>No conversations yet</h3><p class="sm mut mt16">Provider replies and reservation updates will appear here.</p></div>`}</div>`;
        const layout = content.querySelector('[data-message-layout]');
        if(layout && innerWidth<750)layout.style.gridTemplateColumns='1fr';
        document.title = 'Offers & replies | Gather';
    }

    function updateBell() {
        const count = threads('').length;
        for(const bell of document.querySelectorAll('.bell,.dashboardNotifications')) {
            if(count) { bell.setAttribute('aria-label','Offers & provider replies · '+count); bell.title='Offers & provider replies'; }
        }
    }

    document.addEventListener('click',event=>{
        const conversation = event.target.closest('[data-conversation]');
        if(conversation) { selected=conversation.dataset.conversation;render(); }
    });
    document.addEventListener('click',event=>{
        if(!event.target.closest('.bell,.dashboardNotifications') || !threads('').length)return;
        event.preventDefault();event.stopImmediatePropagation();location.assign(href());
    },true);
    document.addEventListener('submit',event=>{
        const form = event.target.closest('[data-plan-reply]');if(!form)return;
        event.preventDefault();const text=new FormData(form).get('message').trim();if(!text)return;
        const thread = threads().find(thread=>thread.id===form.dataset.planReply);
        const saved=state(), request=saved.workspaces[thread.providerId].inquiries.find(inquiry=>inquiry.id===thread.request.id);
        (request.messages ||= []).push(text);(request.timeline ||= []).push({from:'me',text,at:Date.now()});
        memory.setItem(key,JSON.stringify(saved));render();
    });
    document.addEventListener('gather:request-sent',updateBell);
    window.GatherMessages = {threads,href,link,card};
    document.addEventListener('DOMContentLoaded',()=>{
        updateBell();
        const observer=new MutationObserver(updateBell);
        observer.observe(document.querySelector('#dashboardNavbar') || document.body,{childList:true,subtree:true});
        if(location.pathname.endsWith('/messages/messages.html')) { loadNavbar();render(); }
    });

    async function loadNavbar() {
        const navbar = document.createElement('div');
        navbar.className = 'nav';
        navbar.innerHTML =
            '<div class="bar"><a class="brand" href="../home/home.html"><span class="mark"><i></i><i></i><i></i></span>Gather</a><div class="nav-links"><a href="../dashboard/dashboard.html">Dashboard</a><a class="on" aria-current="page" href="../rooms/rooms.html">Rooms</a><a href="../archive/archive.html">Archive</a><a href="../profile/profile.html">Profile</a></div><span style="width:8px"></span><button class="bell" type="button" aria-label="Notifications"><svg class="ic " viewBox="0 0 24 24" aria-hidden="true"><path d="M6 16.5V11a6 6 0 1 1 12 0v5.5l1.5 2h-15z"/><path d="M10 21h4"/></svg><s></s></button><a class="btn s" href="../create/create.html"><svg class="ic " viewBox="0 0 24 24" aria-hidden="true"><path d="M12 5v14M5 12h14"/></svg>New Gather</a><a href="../profile/profile.html" style="padding:0"><span class="av c0">' + (window.gatherCurrentUser?.initials || 'LH') + '</span></a></div>';
        document.querySelector('#dashboardNavbar').replaceChildren(navbar);
    }


})();
