/* Gather planning: catalog data, fixed voting examples, and page rendering are separate. */
(() => {
    'use strict';
    const pageMode = 'final';
    const scriptURL = document.currentScript.src;
    const requestedId =
        new URLSearchParams(location.search).get('room') ||
        new URLSearchParams(location.search).get('id');
    const repository = {
        async json(relative) {
            const response = await fetch(new URL(relative, scriptURL), {
                headers: { Accept: 'application/json' }
            });
            if (!response.ok) throw Error('Request failed (' + response.status + ')');
            return response.json();
        },
        // Rooms, members and who has voted come from the server (never what another member chose).
        async load() {
            const response = await fetch('/api/rooms', {
                headers: { Accept: 'application/json', 'X-Requested-With': 'XMLHttpRequest' }
            });
            if (response.status === 401) {
                location.assign('/pages/login/login.html?returnUrl=' + encodeURIComponent(location.pathname + location.search));
                return new Promise(() => {});
            }
            if (!response.ok) throw Error('Request failed (' + response.status + ')');
            const data = await response.json();
            if (!Array.isArray(data.rooms) || !data.people || !data.types || !data.stages) throw Error('Invalid rooms data');
            return data;
        },
        // Locking and completing are saved by the server in the next step (Exercise 9). Until then nothing is
        // pretended: the change is refused, so the page never shows a plan the database doesn't have.
        async save() {
            throw Error('Locking the plan isn’t connected to the server yet.');
        },
        // The room's top 3 from recommendations rows (GET reads them; POST finds them once everyone has submitted).
        async recommendations(room, generate = false) {
            const url = '/api/rooms/' + encodeURIComponent(room.id) + '/recommendations';
            let payload;
            if (generate) payload = await window.gatherPost(url, {});
            else {
                const response = await fetch(url, { headers: { Accept: 'application/json', 'X-Requested-With': 'XMLHttpRequest' } });
                if (!response.ok) throw Error('Request failed (' + response.status + ')');
                payload = await response.json();
            }
            room.recommendations = payload.items || [];
            room.recommendationMessage = payload.message || '';
            room.candidateCount = payload.candidates;
            return room.recommendations;
        },
        // The latest voting round, sealed by the server: counts and others' choices only after it closes.
        async voting(room) {
            const response = await fetch('/api/rooms/' + encodeURIComponent(room.id) + '/voting', {
                headers: { Accept: 'application/json', 'X-Requested-With': 'XMLHttpRequest' }
            });
            if (!response.ok) throw Error('Request failed (' + response.status + ')');
            room.voting = await response.json();
            return room.voting;
        },
        async change(id, mutate) {
            const found = currentRoom?.id === id ? currentRoom : (await this.load()).rooms.find(room => room.id === id);
            if (!found) throw Error('Room not found');
            // A copy, so a refused save leaves the page's room as the server sent it.
            const room = structuredClone(found);
            await mutate(room);
            await this.save(room);
            return room;
        }
    };
    window.GatherPlanRepository = repository;
    let projectData, people, gatherTypes, rooms;
    let currentRoom,
        renderPage,
        getVotingStatus;
    const pageState = { me: {} };
    const actionHandlers = {},
        pageInitializers = {},
        pageViews = {};
    const content = document.querySelector('#app');
    // Rendering again must cancel the previous animation timers and frame callbacks.
    let cleanupCallbacks = [],
        busy = false,
        returnFocus;
    function closeModal() {
        document.querySelector('.scrim')?.remove();
        document.body.style.overflow = '';
        returnFocus?.focus();
    }
    document.addEventListener('keydown', (event) => {
        const dialog = document.querySelector('.modal');
        if (!dialog) return;
        if (event.key === 'Escape') closeModal();
        if (event.key === 'Tab') {
            const items = [...dialog.querySelectorAll('a[href],button,input')],
                first = items[0],
                last = items.at(-1);
            if (event.shiftKey && document.activeElement === first) {
                event.preventDefault();
                last?.focus();
            } else if (!event.shiftKey && document.activeElement === last) {
                event.preventDefault();
                first?.focus();
            }
        }
    });
    async function loadNavbar() {
        const navbar = document.createElement('div');
        navbar.className = 'nav';
        navbar.innerHTML =
            '<div class="bar"><a class="brand" href="/"><span class="mark"><i></i><i></i><i></i></span>Gather</a><div class="nav-links"><a href="../dashboard/dashboard.html">Dashboard</a><a class="on" aria-current="page" href="../rooms/rooms.html">Rooms</a><a href="../archive/archive.html">Archive</a><a href="../profile/profile.html">Profile</a></div><span style="width:8px"></span><button class="bell" type="button" aria-label="Notifications"><svg class="ic " viewBox="0 0 24 24" aria-hidden="true"><path d="M6 16.5V11a6 6 0 1 1 12 0v5.5l1.5 2h-15z"/><path d="M10 21h4"/></svg><s></s></button><a class="btn s" href="../create/create.html"><svg class="ic " viewBox="0 0 24 24" aria-hidden="true"><path d="M12 5v14M5 12h14"/></svg>New Gather</a><a href="../profile/profile.html" style="padding:0"><span class="av c0">' + (window.gatherCurrentUser?.initials || 'LH') + '</span></a></div>';
        document.querySelector('#dashboardNavbar').replaceChildren(navbar);
    }

    function destination(route) {
        const parts = route.replace(/^#\//, '').split('/');
        const pages = {
            room: '../room/room.html',
            combine: '../combine/combine.html',
            recs: '../recommendations/recommendations.html',
            vote: '../vote/vote.html',
            final: '../final/final.html',
            invite: '../invite/invite.html',
            archive: '../archive/archive.html',
            gallery: '../gallery/gallery.html'
        };
        return (
            (pages[parts[0]] || '../rooms/rooms.html') +
            (parts[1] ? (parts[0] === 'gallery' ? '?archive=' : '?room=') + encodeURIComponent(parts[1]) : '')
        );
    }
    async function initializePage() {
        try {
            data = await repository.load();
            projectData = data;
            people = data.people;
            gatherTypes = data.types;
            rooms = data.rooms;
            currentRoom = requestedId
                ? rooms.find((room) => room.id === requestedId)
                : rooms.find(
                      (room) =>
                          room.stage ===
                          ('final')
                  ) || rooms[0];
            await loadNavbar();
            if (!currentRoom) throw Error('Gather not found');
            if (currentRoom.type !== 'other') {
                if (currentRoom.stage !== 'setup' && currentRoom.stage !== 'prefs') await repository.recommendations(currentRoom);
                if (['vote', 'final', 'done'].includes(currentRoom.stage)) await repository.voting(currentRoom);
            }

            configurePageHelpers();
            configureIconPaths();
            configurePhotoCatalog();
            configureRecommendationFeatures();
            configureFinalPlanFeatures();
            await configurePageRendering();
        } catch (error) {
            console.error(error);
            content.innerHTML =
                '<div class="page wrap"><h2>Gather plan</h2><p class="mt16" role="alert">We couldn’t load this plan.</p><a class="btn mt24" href="../rooms/rooms.html">Back to rooms</a></div>';
        }
    }
    // Page-local values are assigned by startup sections in their original order.
    let data,
        queryElement,
        queryElements;
    let escapeHtml, initials, clamp, getPageContent;
    let iconPaths, icon, photoCatalog, fallbackArtwork;
    let unsplashUrl, person, renderAvatar, renderAvatarStack;
    let createMemberRecord, getRoomType, getRoomHost, isRoomManager;
    let getRoomMembers, sticker, matchBadge, prog;
    let findRoom, memberId, getCurrentParticipant, summaryChips;
    let getRoomRecommendations, stageIndex, mapPins;

    function artSvg(kind) {
        return `<svg viewBox="0 0 400 300" preserveAspectRatio="xMidYMid slice" aria-hidden="true">${fallbackArtwork[kind] || fallbackArtwork.hills}</svg>`;
    }

    function photo(key, options = {}) {
        const photoDetails = photoCatalog[key] || photoCatalog.hike1;
        const [id, kind, gradientStart, gradientEnd, backgroundPosition, zoom] = photoDetails;
        const className = options.cls || '';
        const width = options.w || 800;
        const provider = options.provider && window.GatherProviders.findProvider(options.provider);
        const providerImage = provider?.photos.find(photo => photo.cover)?.url || provider?.photos[0]?.url || window.GatherProviders.photoURL(key);
        const local = id === 'LOCAL' && !providerImage;
        return `<div class="ph ${className} ${local ? 'local' : ''}" style="--g1:${gradientStart};--g2:${gradientEnd};${local ? `--local:var(--hero);--bp:${backgroundPosition};--zoom:${zoom};` : ''}${options.style || ''}"${options.attr ? ' ' + options.attr : ''}>
   ${local ? '' : `<div class="art">${artSvg(kind)}</div>`}
   ${local ? '' : `<img src="${providerImage || unsplashUrl(id, width)}" alt="${escapeHtml(options.alt || '')}" loading="lazy" onload="this.classList.add('ok')" onerror="this.remove()">`}${options.inner || ''}</div>`;
    }

    function mapSvg(options = {}) {
        const width = options.w || 600,
            host = options.h || 400;
        const pins = options.pins || [];
        const rad = options.radius;
        const center = options.center || [width * 0.5, host * 0.5];
        return `<svg viewBox="0 0 ${width} ${host}" preserveAspectRatio="xMidYMid slice" aria-hidden="true">
   <rect width="${width}" height="${host}" fill="#E9EFFA"/>
   <path d="M-20 ${host * 0.78}C${width * 0.2} ${host * 0.62} ${width * 0.35} ${host * 0.9} ${width * 0.6} ${host * 0.8}S${width * 0.9} ${host * 0.6} ${width + 20} ${host * 0.7}V${host + 20}H-20z" fill="#CFE0F7"/>
   <g fill="#CDEEDD"><rect x="${width * 0.08}" y="${host * 0.12}" width="${width * 0.18}" height="${host * 0.2}" rx="26"/><rect x="${width * 0.72}" y="${host * 0.5}" width="${width * 0.2}" height="${host * 0.16}" rx="26"/><circle cx="${width * 0.45}" cy="${host * 0.2}" r="${host * 0.08}"/></g>
   <g stroke="#fff" stroke-width="16" stroke-linecap="round" fill="none"><path d="M0 ${host * 0.35}H${width}"/><path d="M0 ${host * 0.62}C${width * 0.3} ${host * 0.55} ${width * 0.6} ${host * 0.7} ${width} ${host * 0.58}"/><path d="M${width * 0.3} 0V${host}"/><path d="M${width * 0.68} 0C${width * 0.7} ${host * 0.4} ${width * 0.62} ${host * 0.6} ${width * 0.66} ${host}"/></g>
   <g stroke="#FFE9A0" stroke-width="9" stroke-linecap="round" fill="none"><path d="M${width * 0.12} ${host * 0.05}C${width * 0.3} ${host * 0.3} ${width * 0.6} ${host * 0.4} ${width * 0.9} ${host * 0.3}"/></g>
   <g stroke="#fff" stroke-width="5" fill="none"><path d="M${width * 0.5} 0V${host}"/><path d="M0 ${host * 0.2}H${width}"/><path d="M0 ${host * 0.5}H${width}"/><path d="M${width * 0.15} 0V${host}"/><path d="M${width * 0.85} 0V${host}"/></g>
   ${(options.labels || []).map((l) => `<text x="${l[1]}" y="${l[2]}" font-family="Instrument Sans,sans-serif" font-weight="700" font-size="${l[3] || 13}" letter-spacing="1.5" fill="#6a7596" opacity=".8">${l[0]}</text>`).join('')}
   ${rad ? `<circle class="mapr" cx="${center[0]}" cy="${center[1]}" r="${rad}" fill="#3347FF" fill-opacity=".14" stroke="#3347FF" stroke-width="3" stroke-dasharray="9 8" style="transition:r .5s var(--ease)"/>` : ''}
   ${options.route ? `<path class="rt" d="${options.route}" fill="none" stroke="#3347FF" stroke-width="6" stroke-linecap="round" stroke-dasharray="1 14" style="--len:900"/>` : ''}
   ${pins.map((preference, index) => `<g class="marker" style="animation-delay:${0.3 + index * 0.18}s;transform-origin:${preference[0]}px ${preference[1]}px"><circle cx="${preference[0]}" cy="${preference[1] + 2}" r="${preference[3] || 17}" fill="#0e1630" opacity=".15"/><path d="M${preference[0]} ${preference[1]}c-14-16-22-26-22-38a22 22 0 0 1 44 0c0 12-8 22-22 38z" transform="translate(0 0)" fill="${preference[2] || '#FF6A4D'}" stroke="#fff" stroke-width="3"/><circle cx="${preference[0]}" cy="${preference[1] - 38}" r="8" fill="#fff"/>${preference[4] ? `<text x="${preference[0]}" y="${preference[1] - 34}" text-anchor="middle" font-family="Bricolage Grotesque" font-weight="800" font-size="12" fill="#0e1630">${preference[4]}</text>` : ''}</g>`).join('')}
  </svg>`;
    }

    function showToast(message) {
        document.querySelector('.toast')?.remove();
        const node = document.createElement('div');
        node.className = 'toast';
        node.role = 'status';
        node.textContent = message;
        document.body.append(node);
        setTimeout(() => node.remove(), 3000);
    }

    function confetti(count) { window.GatherMotion.confetti(count); }

    function navigateToPage(route) {
        window.GatherMotion.navigate(destination('#/' + route));
    }

    function meetCard(room2) {
        const member = room2.meet || {};
        if (!member.on)
            return `<div class="meet rv"><span class="cap" style="opacity:.7">Meet online</span><h3 style="font-size:1.8rem;margin:10px 0">Plan it on a call?</h3><p class="sm" style="opacity:.75">Add a quick meeting for the group — date, time and one link.</p><button class="btn y mt16" data-act="addmeet" data-r="${room2.id}">${icon('video')}Schedule a meeting</button></div>`;
        const roomMembers = getRoomMembers(room2).slice(0, 4);
        return `<div class="meet rv"><div class="row sp"><span class="chip mint sm"><span class="dot live"></span>Meet online</span>${icon('video')}</div>
   <h3 style="font-size:1.9rem;margin:14px 0 4px">${escapeHtml(member.date)} · ${escapeHtml(member.time)}</h3><p class="sm" style="opacity:.7">${icon('link')} ${escapeHtml(member.link)}</p>
   <div class="grid g2 mt16" style="gap:8px">${roomMembers.map((preference, index) => `<div class="vtile ${index === 0 ? 'pulse' : ''}">${renderAvatar(preference, 'lg')}<span class="xs" style="position:absolute;left:10px;bottom:8px;opacity:.8">${preference.name.split(' ')[0]}</span></div>`).join('')}</div>
   <div class="row sp mt16"><span class="sm" style="opacity:.75">${getRoomMembers(room2).length} invited</span><button class="btn y" data-act="joinmeet">${icon('video')}Join meeting</button></div></div>`;
    }

            /* ================= FINAL PLAN ================= */
    function renderFinalPlanPage(id = 'r4') {
        const room2 = findRoom(id);
        let width;
        if (room2.winner == null) {
            width = 0;
        } else {
            width = room2.winner;
        }
        const recommendations = getRoomRecommendations(room2);
        const eventPlan = room2.eventPlan;
        const guest = room2.members.find(member => member.id === 'me')?.guest;
        const item = eventPlan ? {name: eventPlan.organizer, ph: getRoomType(room2).ph,
            area: room2.area, price: eventPlan.total + ' JD total', providerId: 'partner-' + eventPlan.partnerId,
            why: eventPlan.lines.map(line => `${line.label} × ${line.quantity} · ${line.total} JD${line.note ? ' · '+line.note : ''}`), tags: []}
            : recommendations[width];
        const roomMembers = getRoomMembers(room2);
        const voteCount = room2.voting?.voted ?? roomMembers.length;
        const decision = room2.decidedBy === 'manager' ? 'Picked by the manager' : 'Decided by ' + voteCount + ' people';
        return `<div class="page flush">
   <section class="fhero">${photo(item.ph, { w: 1800, provider: item })}<div class="wrap"><div class="row g16 w rv"><a class="chip" href="#/room/${room2.id}" style="background:#ffffff26;color:#fff">${icon('back')}${escapeHtml(room2.name)}</a><span class="chip" style="background:var(--but);color:var(--ink)">${decision}</span></div>
     <div class="hand rv mt24" style="--i:1;font-size:2.6rem;color:var(--but);rotate:-2deg">we actually decided.</div><h1 class="rv" style="--i:2;margin-top:8px">It’s ${escapeHtml(item.name)}</h1><div class="row g8 w">${eventPlan ? (isRoomManager(room2) && room2.stage === 'final' ? `<a class="btn s" href="#/invite/${room2.id}">Invite guests</a>` : '')
         : window.GatherProviderUI.detailsButton(item) + window.GatherProviderUI.serviceDiscoveryButton(room2)}${guest ? '' : window.GatherMessages.link(room2.id)}</div>
     <p class="rv mt16" style="--i:3;font-size:1.35rem;opacity:.9">${escapeHtml(room2.date)}${room2.time ? ', ' + escapeHtml(room2.time) : ''} · ${escapeHtml(item.area)}</p><div class="row g16 mt24 w rv" style="--i:4">${renderAvatarStack(roomMembers, '', 7)}<span class="stamp" style="color:var(--but);rotate:-5deg">plan locked ✓</span></div></div></section>
   <div class="wrap" style="padding-bottom:100px"><div class="bigticket rv z"><div><div class="cap mut">Date</div><div class="v">${escapeHtml(room2.date)}</div></div><div><div class="cap mut">Time</div><div class="v">${escapeHtml(room2.time || (eventPlan ? 'To be arranged' : ''))}</div></div><div><div class="cap mut">Place</div><div class="v" style="font-size:1.45rem">${escapeHtml(item.name)}</div></div><div><div class="cap mut">Typical spend</div><div class="v">${escapeHtml(item.price)}</div></div></div>
   ${eventPlan ? window.GatherEventRsvp.card(room2) : window.GatherProviderUI.planServices(room2)}
    <div class="grid mt32" style="grid-template-columns:minmax(0,1.5fr) minmax(0,1fr);gap:26px;align-items:start">
     <div class="col" style="gap:26px"><div class="card rv"><div class="row sp"><h3 style="font-size:1.9rem">${eventPlan ? 'What the offer includes' : 'Why the group landed here'}</h3>${eventPlan ? '' : `<div class="score sm" style="rotate:8deg"><div><b>${item.match}</b><small>MATCH</small></div></div>`}</div><ul class="why mt16" style="padding:0">${item.why.map((target) => `<li>${escapeHtml(target)}</li>`).join('')}</ul><div class="row g8 w mt16">${[item.cat, item.hours, ...item.tags].filter(Boolean).map((target) => `<span class="chip sm lil">${escapeHtml(target)}</span>`).join('')}</div></div>
      ${eventPlan ? '' : `<div class="card rv" style="padding:20px"><h3 style="font-size:1.9rem;padding:6px 8px 14px">Getting there</h3><div class="mapbox" style="height:300px;box-shadow:none">${mapSvg({ w: 700, h: 360, pins: [[420, 190, '#FF6A4D', 17, '★']] })}</div><p class="xs mut mt8" style="padding:0 8px">Illustration only. Open directions for the real map and route.</p><div class="row g8 w mt16" style="padding:0 8px"><button class="btn" data-act="directions">${icon('map')}Open directions</button>${window.GatherProviderUI.reservationButton(item, room2)}</div><p class="xs mut mt16" style="padding:0 8px">Send your plan to the provider. They confirm availability before your reservation is agreed. No payment is taken.</p></div>`}</div>
     <div class="col" style="gap:26px"><div class="card rv"><h3 style="font-size:1.9rem">${eventPlan ? 'Room members' : 'Who’s coming'}</h3><div class="mt16 col" style="gap:2px">${roomMembers.map((member) => `<div class="mem">${renderAvatar(member)}<b style="flex:1">${escapeHtml(member.name)}</b>${eventPlan ? '' : '<span class="chip sm mint">Going</span>'}</div>`).join('')}</div></div>
      ${room2.meet && room2.meet.on ? meetCard(room2) : ''}
      <section class="card rv planBrief" id="planBrief" hidden aria-labelledby="planBriefTitle"></section>
      ${guest ? '' : `<div class="card cob rv" style="rotate:1.2deg"><h3 style="font-size:1.8rem">After it happens</h3><p class="sm mt8" style="opacity:.85">Mark the plan complete and it moves to your archive, ready for everyone’s photos.</p><button class="btn y blk mt24" data-act="complete" data-r="${room2.id}">Mark as completed ${icon('check')}</button></div>`}</div></div></div></div>`;
    }

    // C10: the brief, an editable share message (Copy / WhatsApp) and the calendar file. Facts come from C#.
    async function loadPlanBrief(roomId) {
        const host = content.querySelector('#planBrief');
        if (!host) return;
        let brief;
        try {
            const response = await fetch('/api/ai/rooms/' + encodeURIComponent(roomId) + '/plan-brief',
                { headers: { Accept: 'application/json', 'X-Requested-With': 'XMLHttpRequest' } });
            if (!response.ok) return;
            brief = await response.json();
        } catch { return; }
        const calendar = '/final-plan/' + encodeURIComponent(roomId) + '/calendar.ics';
        host.innerHTML = `<div class="row sp w g8"><h3 id="planBriefTitle" style="font-size:1.8rem">Share the plan</h3><span class="chip sm lil">${brief.source === 'ai' ? 'Worded by AI · facts by Gather' : 'Gather summary'}</span></div>
            <ul class="sm mt16 planBriefLines">${brief.lines.map((line) => `<li>${escapeHtml(line)}</li>`).join('')}</ul>
            <label class="field mt16"><span>Message for your group chat</span><textarea class="in" rows="5" maxlength="1000" data-brief-text>${escapeHtml(brief.share)}</textarea></label>
            <div class="row g8 w mt16"><button class="btn s" type="button" data-brief-copy>Copy</button><a class="btn s w" data-brief-whatsapp target="_blank" rel="noopener">Open WhatsApp</a><a class="btn s w" href="${calendar}" download>Add to calendar</a></div>
            <p class="xs mut mt8" role="status" data-brief-status></p>`;
        const text = host.querySelector('[data-brief-text]');
        const whatsapp = host.querySelector('[data-brief-whatsapp]');
        const status = host.querySelector('[data-brief-status]');
        const syncLink = () => { whatsapp.href = 'https://wa.me/?text=' + encodeURIComponent(text.value); };
        syncLink();
        text.addEventListener('input', syncLink);
        host.querySelector('[data-brief-copy]').addEventListener('click', async () => {
            try {
                await navigator.clipboard.writeText(text.value);
                status.textContent = 'Copied.';
            } catch {
                text.select();
                status.textContent = 'Select the text and copy it.';
            }
        });
        host.hidden = false;
    }

    function renderFinalPlanPage2() {
        confetti(70);
    }

    async function change(mutate) {
        if (busy) return;
        busy = true;
        try {
            const updated = await repository.change(currentRoom.id, mutate);
            Object.assign(currentRoom, updated);
            renderPage();
            return updated;
        } catch (error) {
            console.error(error);
            showToast(error.message || 'Changes could not be saved');
        } finally {
            busy = false;
        }
    }

    function getJoinedMembers(room2) {
        return room2.members.filter((member) => member.joined);
    }

    // One small POST to /voting/{action}. A refusal shows the server's message. The caller reloads either way:
    // a 409 means someone else changed the round, so the page should show what is saved now.
    async function postVoting(action, body = {}) {
        try {
            await window.gatherPost('/api/rooms/' + encodeURIComponent(currentRoom.id) + '/voting/' + action, body);
            return true;
        } catch (error) {
            if (error instanceof window.GatherApiError) showToast(error.message);
            else {
                console.error(error);
                showToast('Changes could not be saved');
            }
            return false;
        }
    }

    // The server's view again: /api/rooms for the voted chips, /voting for the round. Then draw it.
    async function reloadVoting() {
        try {
            const fresh = (await repository.load()).rooms.find((room) => room.id === currentRoom.id);
            if (fresh) Object.assign(currentRoom, fresh);
            await repository.voting(currentRoom);
        } catch (error) {
            console.error(error);
            showToast('We couldn’t refresh the vote. Reload the page.');
        }
        renderPage();
    }

    // Runs one voting action at a time, then reloads. Returns whether the server accepted it.
    async function votingAction(action, body = {}) {
        if (busy) return false;
        busy = true;
        try {
            const ok = await postVoting(action, body);
            await reloadVoting();
            return ok;
        } finally {
            busy = false;
        }
    }

    async function openGroupVoting2() {
        if (busy) return;
        busy = true;
        try {
            if (await postVoting('open')) navigateToPage('vote/' + currentRoom.id);
        } finally {
            busy = false;
        }
    }

    async function restartTiedVote2() {
        if (await votingAction('revote')) showToast('Revote started — only tied options remain');
    }

    // Opens a map search for the winning place (its name and area), in a new tab.
    function openDirections() {
        const selected = getRoomRecommendations(currentRoom)[currentRoom.winner ?? 0];
        window.open(
            'https://www.google.com/maps/search/?api=1&query=' + encodeURIComponent(selected.name + ' ' + selected.area),
            '_blank',
            'noopener,noreferrer'
        );
    }

    function joinOnlineMeeting() {
        const value = currentRoom.meet?.link;
        if (!value || value.includes('meet.gather.app'))
            return showToast('This is a demo meeting link. Edit it in your Gather room.');
        try {
            const link = new URL(value);
            if (link.protocol === 'https:')
                window.open(link.href, '_blank', 'noopener,noreferrer');
        } catch {
            showToast('Meeting link is invalid');
        }
    }

    function addOnlineMeeting() {
        return navigateToPage('room/' + currentRoom.id);
    }

    async function completeGather2(button) {
        button.disabled = true;
        try {
            await window.gatherPost('/api/rooms/' + encodeURIComponent(currentRoom.id) + '/final/complete', {});
            navigateToPage('gallery/a-' + currentRoom.id);
        } catch (error) {
            showToast(error.message || 'The plan could not be completed.');
            button.disabled = false;
        }
    }
    function configurePageHelpers() {
/* ================= GATHER — core ================= */
        queryElement = (selector, rootElement = document) => rootElement.querySelector(selector);
        queryElements = (selector, rootElement = document) => [...rootElement.querySelectorAll(selector)];

        escapeHtml = (text) =>
            String(text ?? '').replace(
                /[&<>"]/g,
                (color) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' })[color]
            );

        initials = (fullName) =>
            fullName
                .split(' ')
                .map((width) => width[0])
                .join('')
                .slice(0, 2)
                .toUpperCase();

        clamp = (value, minimum, maximum) => Math.max(minimum, Math.min(maximum, value));

        getPageContent = () => queryElement('#app');
    }

    function configureIconPaths() {

            /* ---------- icons ---------- */
        iconPaths = window.GatherArt.iconPaths;

        icon = (iconName, className = '') =>
            `<svg class="ic ${className}" viewBox="0 0 24 24" aria-hidden="true">${iconPaths[iconName] || ''}</svg>`;
    }

    function configurePhotoCatalog() {

            /* ---------- photography ---------- */
            /* [unsplash id, scene, g1, g2] — hotlinked; every photo has a drawn fallback so nothing ever looks broken */
        photoCatalog = projectData.photos;

        fallbackArtwork = window.GatherArt.fallbackArtwork;

        unsplashUrl = (id, width) =>
            `https://images.unsplash.com/photo-${id}?auto=format&fit=crop&w=${width}&q=70`;

        person = (id) => people[id] || { id, name: id, c: 0 };

        renderAvatar = (member, className = '', extra = '') =>
            `<span class="av c${member.c} ${className}" title="${escapeHtml(member.name)}" ${extra}>${member.id === 'me' && typeof pageState !== 'undefined' && pageState.me && pageState.me.avatar ? `<img src="${escapeHtml(pageState.me.avatar)}" alt="">` : initials(member.name)}</span>`;

        renderAvatarStack = (list, className = '', maximumVisible = 6) =>
            `<span class="stack ${className}">${list
                .slice(0, maximumVisible)
                .map((member, index) => renderAvatar(member, '', `style="--i:${index}"`))
                .join(
                    ''
                )}${list.length > maximumVisible ? `<span class="av sm c2" style="margin-left:-9px">+${list.length - maximumVisible}</span>` : ''}</span>`;

        createMemberRecord = (person2, options = {}) => ({
            id: person2.id,
            name: person2.name,
            c: person2.c,
            prefs: false,
            voted: false,
            joined: true,
                ...options
        });

        getRoomType = (room2) => gatherTypes[room2.type] || gatherTypes.other;

        getRoomHost = (room2) => room2.members.find((member) => member.host) || room2.members[0];

        isRoomManager = (room2) => {
            const host = getRoomHost(room2);
            return host && host.id === 'me';
        };

        getRoomMembers = (room2) => room2.members.map((member) => ({ ...person(member.id), ...member }));

        sticker = (text, classes = '', style = '') =>
            `<span class="sticker ${classes}" style="${style}">${text}</span>`;

        matchBadge = (count, className = '') =>
            `<div class="score ${className}"><div><b data-count="${count}" data-suffix="%">0%</b><small>GROUP MATCH</small></div></div>`;

        prog = (preference, className = '') => `<div class="prog ${className}"><i data-w="${preference}"></i></div>`;

        findRoom = (id) => rooms.find((room) => room.id === id) || currentRoom;

        memberId = projectData.currentUserId || 'me';

        getCurrentParticipant = () =>
            currentRoom.members.find((member) => member.id === memberId && member.joined);

        summaryChips = (room2) => {
            const members = room2.members.filter((member) => member.joined),
                prefs = Object.values(room2.preferences || {});
            if (!prefs.length)
                return [members.length + ' people', 'Waiting for preferences'];
            const caption = Math.min(...prefs.map((preference) => preference.budget));
            const wishes = [
                ...new Set(prefs.flatMap((preference) => Object.values(preference.selections || {}).flat()))
            ];
            return [members.length + ' people', 'Up to ' + caption + ' JD', ...wishes.slice(0, 3)];
        };

        // Saved rows from the server; an item without a photo uses its room type's photo.
        getRoomRecommendations = (room2) =>
            (room2.recommendations || []).map((item) => ({ ...item, ph: item.ph || getRoomType(room2)?.ph }));

        stageIndex = (key) => projectData.stages.findIndex((stage) => stage.k === key);
    }

    function configureRecommendationFeatures() {

            /* ================= RECOMMENDATIONS ================= */
        mapPins = (recs) => [
            [170, 300, '#FF6A4D', 17, '1'],
            [420, 200, '#3347FF', 17, '2'],
            [540, 340, '#3FAE84', 17, '3']
        ];
    }

    function configureFinalPlanFeatures() {

            /* ================= FINAL PLAN ================= */
        pageViews.final = renderFinalPlanPage;

        pageInitializers.final = renderFinalPlanPage2;

            // The server's sealed status (GET /voting) in the shape the cards read. Counts stay null until the round closes.
        getVotingStatus = (room2) => {
            const recommendations = getRoomRecommendations(room2),
                server = room2.voting || {},
                counts = server.counts || null,
                top = server.top || [];
            return {
                R: recommendations,
                allowed: server.allowed || [],
                total: server.total ?? getJoinedMembers(room2).length,
                voted: server.voted || 0,
                complete: !!server.complete,
                counts,
                max: counts && top.length ? counts[top[0]] : 0,
                top,
                // A tied revote broken by the best match shows like any decided round.
                tie: !!server.tie && server.tieBreak !== 'match',
                winner: server.winner ?? null,
                mine: server.mine ?? null,
                // Who took part in this round; never what they chose.
                votedBy: server.votedBy || [],
                revote: !!server.revote,
                managerPicks: !!server.managerPicks,
                tieBreak: server.tieBreak || null,
                matchScores: server.matchScores || []
            };
        };

        actionHandlers.openvote = openGroupVoting2;

        actionHandlers.revote = restartTiedVote2;

        actionHandlers.directions = openDirections;

        actionHandlers.joinmeet = joinOnlineMeeting;

        actionHandlers.addmeet = addOnlineMeeting;

        actionHandlers.complete = completeGather2;
    }

    async function configurePageRendering() {

        renderPage = renderCurrentPlanningPage;

        

        content.addEventListener('click', (event) => {
            const button = event.target.closest('[data-act]');
            if (button && !button.disabled) actionHandlers[button.dataset.act]?.(button);
        });

        window.addEventListener('storage', event => {
            if (event.key === window.GatherProviders.STORAGE_KEY) renderPage();
        });
        window.addEventListener('storage', async (event) => {
            if (event.key === 'gather.rooms.created.v1') {
                const updated = (await repository.load()).rooms.find(
                    (room) => room.id === currentRoom.id
                );
                if (updated) {
                    Object.assign(currentRoom, updated);
                    renderPage();
                }
            }
        });

        renderPage();
    }

    /* ---------- Render the page, then attach its presentation and controls ---------- */
    // Separate page markup, permission controls, and animation setup for easier maintenance.
    function renderCurrentPlanningPage() {
        // The same suspension check as room.js (adminStatus comes from /api/rooms).
        if (currentRoom.adminStatus === 'Suspended') {
            content.innerHTML = '<div class="page wrap"><h1>This room is suspended</h1><p class="mut mt16">The room is unavailable while it is under admin review.</p><a class="btn mt24" href="../rooms/rooms.html">Back to rooms</a></div>';
            return;
        }
        cleanupCallbacks.forEach((clean) => clean());
        cleanupCallbacks = [];
        if (!['final', 'done'].includes(currentRoom.stage)) {
            content.innerHTML =
                '<div class="page wrap"><h2>The plan isn’t locked yet</h2><p class="mt16 mut">Finish voting first.</p><a class="btn mt24" href="' +
                destination('#/vote/' + currentRoom.id) +
                '">Open voting</a></div>';
            return;
        }
        if (currentRoom.type === 'other' && !currentRoom.eventPlan) {
            content.innerHTML = '<div class="page wrap"><h2>The event plan is unavailable</h2></div>';
            return;
        }
        const matching = getRoomRecommendations(currentRoom);
        
        window.GatherPlanContext.set(currentRoom, matching[currentRoom.winner ?? 0], matching);
        content.innerHTML = pageViews[pageMode](currentRoom.id);
        content.classList.add('planContent');
        initializePlanningMarkup();
        updatePlanningControls();
        initializeCombinationProgress();
        window.GatherProviderUI.refreshRequestStatuses(currentRoom);
    }

    function initializePlanningMarkup() {
        content
            .querySelectorAll('a[href^="#/"]')
            .forEach((link) => (link.href = destination(link.getAttribute('href'))));
        content
            .querySelectorAll('.rv')
            .forEach((node) => requestAnimationFrame(() => node.classList.add('vis')));
        content
            .querySelectorAll('[data-w]')
            .forEach((node) =>
                                requestAnimationFrame(() => (node.style.width = node.dataset.w + '%'))
                            );
        content
            .querySelectorAll('[data-count]')
            .forEach(
                                (node) =>
                                    (node.textContent = node.dataset.count + (node.dataset.suffix || ''))
                            );
    }

    function updatePlanningControls() {
        
        
        {
            loadPlanBrief(currentRoom.id);
            const button = content.querySelector('[data-act=complete]');
            if (button) {
                button.disabled = currentRoom.stage === 'done' || !isRoomManager(currentRoom);
                if (currentRoom.stage === 'done') button.textContent = 'Completed ✓';
            }
        }
    }

    function initializeCombinationProgress() {
        
    }

    window.GatherProviders.ready.then(initializePage);
})();
