/* Offers and replies use the existing Gather cards and buttons. */
(() => {
    // X12: readable dates and times instead of raw ISO text.
    const niceDate = (iso) => { const d = new Date(String(iso) + 'T00:00:00'); return isNaN(d) ? String(iso || '') : d.toLocaleDateString('en-US', { weekday: 'short', month: 'short', day: 'numeric' }); };
    const niceTime = (hhmm) => { const [h, m] = String(hhmm).split(':').map(Number); if (isNaN(h)) return String(hhmm || ''); return new Date(2000, 0, 1, h, m || 0).toLocaleTimeString('en-US', { hour: 'numeric', minute: '2-digit' }); };
    const whenText = (value) => { const d = new Date(/Z|[+-]\d\d:\d\d$/.test(String(value)) ? value : String(value) + 'Z'); return isNaN(d) ? '' : d.toLocaleString('en-US', { timeZone: 'Asia/Amman', month: 'short', day: 'numeric', hour: 'numeric', minute: '2-digit' }); };
    if (!document.getElementById('gatherMessagesStyle')) {
        const style = document.createElement('style');
        style.id = 'gatherMessagesStyle';
        style.textContent = '@media (max-width: 720px) { [data-message-layout] { grid-template-columns: 1fr !important; } }';
        document.head.append(style);
    }
    'use strict';
    if (window.GatherMessages) return;
    const root = new URL('../', document.currentScript.src);
    const params = new URLSearchParams(location.search);
    const roomId = params.get('room') || '';
    const escape = value => String(value ?? '').replace(/[&<>"']/g, char => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[char]));
    const threadsByRoom = new Map();
    let selected = Number(params.get('request'));
    let selection = 0;
    let unreadCount = null;

    async function get(url) {
        const response = await fetch(url, { headers: { Accept: 'application/json', 'X-Requested-With': 'XMLHttpRequest' } });
        if (!response.ok) throw Error('Couldn’t load this information. Please try again.');
        return response.json();
    }

    function href(id = roomId) {
        return new URL('pages/messages/messages.html' + (id ? '?room='+encodeURIComponent(id) : ''),root).href;
    }

    function threadCount(id) {
        if (!window.gatherCurrentUser) return;
        const key = String(id);
        if (threadsByRoom.has(key)) return;
        threadsByRoom.set(key, 0);
        get('/api/rooms/' + encodeURIComponent(key) + '/threads').then(threads => {
            const count = threads.length;
            threadsByRoom.set(key, count);
            for (const node of document.querySelectorAll('[data-thread-count],[data-thread-card]')) {
                if (node.dataset.threadCount === key)
                    node.textContent = node.closest('a') ? (count ? ' · '+count : '') : count+' conversations';
                if (node.dataset.threadCard === key && count) node.hidden = false;
            }
        }).catch(()=>threadsByRoom.delete(key));
    }

    function link(id) {
        const count = threadsByRoom.get(String(id)) || 0;
        threadCount(id);
        return `<a class="provider-open" href="${href(id)}">Offers & replies<span data-thread-count="${escape(id)}">${count ? ' · '+count : ''}</span> →</a>`;
    }

    function card(room) {
        const count = threadsByRoom.get(String(room.id)) || 0;
        threadCount(room.id);
        return `<div class="card flat rv" data-thread-card="${escape(room.id)}"${room.stage === 'final' || count ? '' : ' hidden'}><div class="row sp w"><h3>Offers & replies</h3><span class="chip sm mint" data-thread-count="${escape(room.id)}">${count} conversations</span></div><p class="sm mut mt16">Your brief, provider offers and replies stay with this plan.</p><a class="btn s w mt16" href="${href(room.id)}">Open conversations →</a></div>`;
    }

    function messageList(panel, thread, conversation) {
        panel.replaceChildren();
        if (!conversation.messages.length) {
            const empty = document.createElement('p');
            empty.className = 'sm mut mt24';
            empty.textContent = 'Your request is sent. The provider’s reply will appear here.';
            panel.append(empty);
            return;
        }

        for (const message of conversation.messages) {
            const mine = message.side === conversation.side;
            const card = document.createElement('div');
            card.className = 'card ' + (mine ? 'lil' : 'mint') + ' mt16';
            card.style.cssText = 'box-shadow:none;padding:18px;max-width:92%;' + (mine ? 'margin-left:auto' : '');
            const author = document.createElement('span');
            author.className = 'cap';
            author.style.fontSize = '10px';
            author.textContent = (mine ? 'You' : thread.name) + (message.at ? ' · ' + whenText(message.at) : '');
            const text = document.createElement('p');
            text.className = 'sm mt8';
            text.style.whiteSpace = 'pre-wrap';
            text.textContent = message.text;
            card.append(author,text);
            if (message.offerLines?.length) {
                const lines = document.createElement('ul');
                for (const line of message.offerLines) {
                    const item = document.createElement('li');
                    item.textContent = line.label + ' × ' + line.quantity + ' · ' + line.lineTotal + ' JD' +
                        (line.note ? ' · ' + line.note : '');
                    lines.append(item);
                }
                card.append(lines);
            }
            panel.append(card);
        }
    }

    function render(all, current) {
        const content = document.querySelector('#app');
        content.innerHTML = `<div class="page wrap"><div class="row sp w"><a class="chip" href="${roomId?new URL('pages/room/room.html?room='+encodeURIComponent(roomId),root).href:new URL('pages/rooms/rooms.html',root).href}">← ${roomId?'Your room':'Rooms'}</a><span class="chip sm lil">Your conversations</span></div><h1 class="mt24" style="font-size:clamp(2rem,4vw,3.4rem)">Your conversations</h1><p class="mut mt16" style="max-width:58ch">Offers, reservation updates and provider replies arrive here, with the plan they belong to.</p>
            ${current?`<div class="grid mt32" style="grid-template-columns:minmax(220px,.8fr) minmax(0,2fr);gap:24px" data-message-layout><aside class="card" style="padding:18px"><h3>Inbox</h3><div class="col mt24" style="gap:10px">${all.map(thread=>`<button class="btn s ${thread.id===selected?'':'w'}" style="text-align:left;justify-content:flex-start;white-space:normal" data-conversation="${thread.id}">${escape(thread.name)}<br><small>${escape(thread.room)}</small></button>`).join('')}</div></aside>
            <section class="card" style="padding:28px;min-width:0"><div class="row sp w g16"><div><h3>${escape(current.name)}</h3><p class="sm mut mt8">${escape(current.room)}</p></div><span class="chip sm mint">${current.offerReady?'Offer received':escape(current.status)}</span></div>
            <div class="card lil mt24" style="box-shadow:none;padding:18px"><span class="cap" style="font-size:10px">The attached plan</span><p class="sm mt8"><b>${escape(current.occasion)}</b> · ${escape(current.place)}<br>${escape(niceDate(current.date))}${current.time ? ' · ' + escape(niceTime(current.time)) : ''} · ${Number(current.size) === 1 ? '1 person' : escape(current.size) + ' people'}${current.budget == null ? '' : `<br>${escape(current.budget)} JD total budget`}</p>${current.note?`<p class="sm mt8">${escape(current.note)}</p>`:''}</div>
            <div data-message-list aria-live="polite"></div><form class="mt24" data-plan-reply="${current.id}"><label class="field"><span>Reply about this plan</span><textarea class="in" name="message" rows="3" required maxlength="1000" placeholder="Ask about the details…" style="width:100%;resize:vertical"></textarea></label><p class="sm" role="alert" data-message-error hidden></p><button class="btn mt16" type="submit">Send reply →</button></form></section></div>`:
            (window.gatherEmptyState ? `<div class="mt32">${window.gatherEmptyState({ compact: true, icon: 'chat', tone: 'cob', title: 'No conversations yet', text: 'When you ask a place about your plan, their replies and offers appear here.', action: { label: 'Open your rooms', href: '/pages/rooms/rooms.html' } })}</div>`
                : `<div class="card mt32"><h3>No conversations yet</h3><p class="sm mut mt16">Provider replies and reservation updates will appear here.</p></div>`)}</div>`;
        updateMessageLayout();
        document.title = 'Offers & replies | Gather';
    }

    function updateMessageLayout() {
        const layout = document.querySelector('[data-message-layout]');
        if (layout) layout.style.gridTemplateColumns = innerWidth < 750 ? '1fr' : 'minmax(220px,.8fr) minmax(0,2fr)';
    }
    window.addEventListener('resize', updateMessageLayout);

    const messagesUrl = id => '/api/requests/' + encodeURIComponent(id) + '/messages';
    let threads = [];

    async function openThread(id) {
        const current = threads.find(thread=>thread.id===id) || threads[0];
        selected = current?.id;
        const version = ++selection;
        render(threads,current);
        if (!current) return;
        const panel = document.querySelector('[data-message-list]');
        panel.textContent = 'Loading replies…';
        try {
            const conversation = await get(messagesUrl(selected));
            if (version !== selection) return;
            messageList(panel,current,conversation);
            updateBell();
        } catch(error) {
            if (version === selection) panel.textContent = error.message;
        }
    }

    function paintBell() {
        if (unreadCount == null) return;
        for (const bell of document.querySelectorAll('.bell,.dashboardNotifications')) {
            bell.setAttribute('aria-label', unreadCount ? 'Notifications · '+unreadCount+' unread' : 'Notifications');
            bell.querySelector('.notificationDot,s')?.toggleAttribute('hidden', !unreadCount);
        }
    }

    let countRefresh = 0;
    async function updateBell() {
        if (!window.gatherCurrentUser || !document.querySelector('.bell,.dashboardNotifications')) return;
        const refresh = ++countRefresh;
        try {
            const { count } = await get('/api/notifications/count');
            if (refresh !== countRefresh) return;
            unreadCount = count;
            paintBell();
        } catch { /* The panel can retry when opened. */ }
    }

    function closeBell() {
        document.querySelector('.dashboardNotificationsPanel')?.remove();
        for (const bell of document.querySelectorAll('.bell,.dashboardNotifications'))
            bell.setAttribute('aria-expanded', 'false');
    }

    async function openBell(bell) {
        if (document.querySelector('.dashboardNotificationsPanel')) { closeBell(); return; }
        const panel = document.createElement('section');
        panel.className = 'dashboardNotificationsPanel';
        panel.setAttribute('aria-label','Notifications');
        panel.innerHTML = '<div class="row sp"><h3>Notifications</h3><button class="chip" type="button" aria-label="Close notifications">×</button></div><div data-bell-list>Loading notifications…</div>';
        panel.querySelector('button').addEventListener('click',()=>{ closeBell(); bell.focus(); });
        bell.setAttribute('aria-expanded','true');
        document.body.append(panel);
        const list = panel.querySelector('[data-bell-list]');
        try {
            const [rows] = await Promise.all([notifications(), updateBell()]);
            list.replaceChildren();
            if (!rows.length) list.textContent = 'All caught up.';
            if (rows.some(row=>!row.readAt)) {
                const all = document.createElement('button');
                all.type = 'button'; all.className = 'chip'; all.textContent = 'Mark all as read';
                all.addEventListener('click',async()=>{
                    all.disabled = true;
                    try {
                        await markRead();
                        closeBell(); updateBell(); bell.focus();
                    } catch(error) {
                        all.disabled = false;
                        const feedback = document.createElement('p');
                        feedback.setAttribute('role','alert'); feedback.textContent = error.message;
                        list.append(feedback);
                    }
                });
                list.append(all);
            }
            for (const row of rows) {
                const item = document.createElement('p');
                const line = document.createElement(row.href ? 'a' : 'span');
                line.textContent = row.title + (row.detail ? ' · '+row.detail : '');
                if (!row.readAt) {
                    line.classList.add('b');
                    const fresh = document.createElement('span');
                    fresh.className = 'chip sm but'; fresh.textContent = 'New'; fresh.style.marginRight = '6px';
                    item.append(fresh);
                }
                const time = document.createElement('small');
                time.className = 'mut'; time.style.display = 'block';
                time.textContent = whenText(row.createdAt);
                if (row.href) {
                    line.href = row.href;
                    line.addEventListener('click',async event=>{
                        if (row.readAt || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
                        event.preventDefault();
                        try { await markRead(row.id); } catch { /* Keep the destination available. */ }
                        location.assign(line.href);
                    });
                }
                item.append(line, time); list.append(item);
            }
        } catch(error) { list.textContent = error.message; }
    }

    document.addEventListener('click',event=>{
        const button = event.target.closest('[data-conversation]');
        if (button) openThread(Number(button.dataset.conversation));
        const bell = event.target.closest('.bell,.dashboardNotifications');
        if (bell && !event.defaultPrevented && window.gatherCurrentUser) { event.preventDefault(); openBell(bell); }
    });
    document.addEventListener('submit',async event=>{
        const form = event.target.closest('[data-plan-reply]');
        if(!form)return;
        event.preventDefault();
        const button = form.querySelector('button');
        if (button.disabled) return;
        const errorField = form.querySelector('[data-message-error]');
        errorField.hidden = true;
        button.disabled = true;
        const id = Number(form.dataset.planReply);
        try {
            await gatherPost(messagesUrl(id),{body:new FormData(form).get('message')});
            if (id === selected && form.isConnected) await openThread(id);
        } catch(error) {
            errorField.textContent = error.message;
            errorField.hidden = false;
        } finally { button.disabled = false; }
    });
    window.addEventListener('focus',updateBell);
    const notifications = () => get('/api/notifications');
    async function markRead(id) {
        await gatherPost('/api/notifications/read', {id});
        updateBell();
    }
    window.GatherMessages = {href,link,card,updateBell,notifications,markRead};
    document.addEventListener('DOMContentLoaded',async()=>{
        const navbar = document.querySelector('#dashboardNavbar');
        if (navbar && window.gatherCurrentUser) {
            const observer = new MutationObserver(records=>{
                if (records.some(record=>[...record.addedNodes].some(node=>node.nodeType===1))) updateBell();
            });
            observer.observe(navbar,{childList:true});
        }
        updateBell();
        if(!location.pathname.endsWith('/messages/messages.html')) return;
        loadNavbar();
        try {
            threads = await get(roomId ? '/api/rooms/'+encodeURIComponent(roomId)+'/threads' : '/api/rooms/threads');
            await openThread(selected);
        } catch(error) {
            document.querySelector('#app [role="status"]').textContent = error.message;
        }
    });

    function loadNavbar() {
        const navbar = document.createElement('div');
        navbar.className = 'nav';
        navbar.innerHTML =
            '<div class="bar"><a class="brand" href="/"><span class="mark"><i></i><i></i><i></i></span>Gather</a><div class="nav-links"><a href="../dashboard/dashboard.html">Dashboard</a><a href="../rooms/rooms.html">Rooms</a><a href="../archive/archive.html">Archive</a><a class="on" aria-current="page" href="../profile/profile.html">Profile</a></div><span style="width:8px"></span><button class="bell" type="button" aria-label="Notifications"><svg class="ic " viewBox="0 0 24 24" aria-hidden="true"><path d="M6 16.5V11a6 6 0 1 1 12 0v5.5l1.5 2h-15z"/><path d="M10 21h4"/></svg><s></s></button><a class="btn s" href="../create/create.html"><svg class="ic " viewBox="0 0 24 24" aria-hidden="true"><path d="M12 5v14M5 12h14"/></svg>New Gather</a><a href="../profile/profile.html" aria-label="Your profile" style="padding:0"><span class="av c0"></span></a></div>';
        navbar.querySelector('.av').textContent = window.gatherCurrentUser?.initials || '';
        document.querySelector('#dashboardNavbar').replaceChildren(navbar);
    }
})();
