/* Gather Room and Meet Online, with room data and actions from the server (/api/rooms). */
(() => {
    'use strict';
    const requestedId =
        new URLSearchParams(location.search).get('room') ||
        new URLSearchParams(location.search).get('id');
    // ?join=CODE: the room's invite link.
    const joinCode = new URLSearchParams(location.search).get('join');
    const roomUrl = (id) => '/pages/room/room.html?room=' + encodeURIComponent(id);
    const go = (url) => (window.GatherMotion ? window.GatherMotion.navigate(url) : location.assign(url));
    const repository = {
        async load() {
            const data = await this.getJSON('/api/rooms');
            if (!Array.isArray(data.rooms) || !data.people || !data.types || !data.stages)
                throw Error('Invalid rooms data');
            return data;
        },
        // The safe preview behind a join link, or null when the code doesn't work (204).
        async preview(code) {
            return this.getJSON('/api/rooms/invitation?code=' + encodeURIComponent(code));
        },
        async getJSON(url) {
            // X-Requested-With makes the server answer 401 instead of redirecting to the login HTML.
            const response = await fetch(url, {
                headers: { Accept: 'application/json', 'X-Requested-With': 'XMLHttpRequest' }
            });
            if (response.status === 401) {
                location.assign('/pages/login/login.html?returnUrl=' + encodeURIComponent(location.pathname + location.search));
                return new Promise(() => {});
            }
            if (response.status === 204) return null;
            if (!response.ok) throw Error('Request failed (' + response.status + ')');
            return response.json();
        },
        post(id, action, data) {
            return gatherPost('/api/rooms/' + encodeURIComponent(id) + '/' + action, data);
        }
    };
    window.GatherRoomRepository = repository;
    const content = document.querySelector('#app');
    let projectData, people, gatherTypes, gatherStages;
    let rooms, currentRoom, renderPage, meetingDialog;
    let returnFocus;
    const actions = {};
    // Restore focus after closing so keyboard users return to the control they opened.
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
            const items = [
                ...dialog.querySelectorAll('button:not(:disabled),input,a[href],textarea,select')
            ];
            const first = items[0],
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
            '<div class="bar"><a class="brand" href="/"><span class="mark"><i></i><i></i><i></i></span>Gather</a><div class="nav-links"><a href="../dashboard/dashboard.html">Dashboard</a><a class="on" aria-current="page" href="../rooms/rooms.html">Rooms</a><a href="../archive/archive.html">Archive</a><a href="../profile/profile.html">Profile</a></div><span style="width:8px"></span><button class="bell" type="button" aria-label="Notifications"><svg class="ic " viewBox="0 0 24 24" aria-hidden="true"><path d="M6 16.5V11a6 6 0 1 1 12 0v5.5l1.5 2h-15z"/><path d="M10 21h4"/></svg><s></s></button><a class="btn s" href="../create/create.html"><svg class="ic " viewBox="0 0 24 24" aria-hidden="true"><path d="M12 5v14M5 12h14"/></svg>New Gather</a><a href="../profile/profile.html" aria-label="Your profile" style="padding:0"><span class="av c0">' + (window.gatherCurrentUser?.initials || '') + '</span></a></div>';
        document.querySelector('#dashboardNavbar').replaceChildren(navbar);
    }

    function destination(route) {
        const parts = route.replace(/^#\//, '').split('/');
        const pages = {
            rooms: '../rooms/rooms.html',
            invite: '../invite/invite.html',
            room: 'room.html',
            prefs: '../preferences/preferences.html',
            recs: '../recommendations/recommendations.html',
            vote: '../vote/vote.html',
            final: '../final/final.html',
            combine: '../combine/combine.html',
            archive: '../archive/archive.html'
        };
        const target = pages[parts[0]] || '../dashboard/dashboard.html';
        if (!parts[1]) return target;
        return (
            target +
            '?room=' +
            encodeURIComponent(parts[1]) +
            (parts[2] ? '&step=' + encodeURIComponent(parts[2]) : '')
        );
    }
    // After each action the rooms are read again, so the page shows what the server saved.
    async function reloadRooms() {
        projectData = await repository.load();
        rooms = projectData.rooms;
        people = projectData.people;
        currentRoom = rooms.find((room) => room.id === currentRoom.id) || currentRoom;
    }

    // The join-link preview drawn with the existing invitation design: "me" is listed as not joined yet.
    function roomFromPreview(preview) {
        return {
            id: preview.id,
            name: preview.name,
            type: preview.type,
            // A join link only names the room: no dates, area or people.
            area: preview.area || '',
            window: preview.window || '',
            note: '',
            stage: 'setup',
            votes: {},
            adminStatus: preview.adminStatus,
            guestInvite: preview.guestInvite,
            members: [
                ...(preview.members || []).map((member, index) => ({
                    id: 'p' + index, name: member.name, c: member.c, host: member.host,
                    joined: true, prefs: false, voted: false, avatar: member.avatar
                })),
                { id: 'me', name: people.me.name, c: people.me.c, host: false, joined: false, prefs: false, voted: false }
            ]
        };
    }

    // SYNC-01: one friendly page for every invitation or link that no longer works (finished room, cancelled or
    // expired invitation, group already planning). It says nothing about the room itself.
    function unavailableView() {
        return '<div class="page wrap"><h1 style="font-size:clamp(2.4rem,6vw,4.4rem)">This invitation is no longer available</h1>' +
            '<p class="mt16 mut">The Gather may have finished, the invitation may have been cancelled, or the group may already ' +
            'be planning. If you still want to join, ask the person who invited you to send a new invitation.</p>' +
            '<a class="btn mt24" href="../rooms/rooms.html">Go to your rooms</a></div>';
    }

    async function initializePage() {
        try {
            projectData = await repository.load();
            rooms = projectData.rooms;
            people = projectData.people;
            gatherTypes = projectData.types;
            gatherStages = projectData.stages;
            if (joinCode) {
                const preview = await repository.preview(joinCode);
                const mine = preview && rooms.find((room) => room.id === preview.id);
                // Already in this room: open it instead of the invitation.
                if (mine?.members.some((member) => member.id === 'me' && member.joined)) {
                    location.replace(roomUrl(preview.id));
                    return;
                }
                currentRoom = mine || (preview && roomFromPreview(preview));
                if (!currentRoom) {
                    await loadNavbar();
                    content.innerHTML = unavailableView();
                    return;
                }
            } else {
                currentRoom = requestedId ? rooms.find((room) => room.id === requestedId) : rooms[0];
            }
            await loadNavbar();
            if (!currentRoom) {
                // A room id from an old invitation email or link: the same message as an expired join link.
                content.innerHTML = requestedId ? unavailableView()
                    : '<div class="page wrap"><h2>Gather not found</h2><p class="mt16 mut">Open a room from your Rooms page.</p><a class="btn mt24" href="../rooms/rooms.html">Rooms</a></div>';
                return;
            }

            configurePageHelpers();
            configureIconPaths();
            configurePhotoCatalog();
            configurePageRendering();
        } catch (error) {
            console.error(error);
            content.innerHTML =
                '<div class="page wrap"><h2>Gather room</h2><p class="mt16" role="alert">We couldn’t load this room. Check your connection, then try again.</p><button class="btn mt24" data-retry>Try again</button></div>';
        }
    }
    // Page-local values are assigned by startup sections in their original order.
    let escapeHtml;
    let clamp, iconPaths, icon;
    let photoCatalog, fallbackArtwork, unsplashUrl, person;
    let renderAvatar, renderAvatarStack, getRoomType;
    let getRoomHost, isRoomManager, getRoomMembers, stageIndex;
    let findRoom, prog;

    function artSvg(kind) {
        return `<svg viewBox="0 0 400 300" preserveAspectRatio="xMidYMid slice" aria-hidden="true">${fallbackArtwork[kind] || fallbackArtwork.hills}</svg>`;
    }

    function photo(key, options = {}) {
        const photoDetails = photoCatalog[key] || photoCatalog.hike1;
        const [id, kind, gradientStart, gradientEnd, backgroundPosition, zoom] = photoDetails;
        const className = options.cls || '';
        const width = options.w || 800;
        const local = id === 'LOCAL';
        return `<div class="ph ${className} ${local ? 'local' : ''}" style="--g1:${gradientStart};--g2:${gradientEnd};${local ? `--local:var(--hero);--bp:${backgroundPosition};--zoom:${zoom};` : ''}${options.style || ''}"${options.attr ? ' ' + options.attr : ''}>
   ${local ? '' : `<div class="art">${artSvg(kind)}</div>`}
   ${local ? '' : `<img src="${unsplashUrl(id, width)}" alt="${escapeHtml(options.alt || '')}" loading="lazy" onload="this.classList.add('ok')" onerror="this.remove()">`}${options.inner || ''}</div>`;
    }

    // What the group has so far: counts and yes/no answers, never what somebody chose.
    function constraintsFor(room2) {
        const text = window.GatherGroupText;
        const summary = [
            ['Planning window', room2.window, 'cal'],
            ['Times everyone is free', text.freeDays(room2), 'clock'],
            ['Budgets', text.budget(room2), 'wallet'],
            ['Area', text.area(room2), 'pin']
        ].filter(([, value]) => value);
        if (room2.type !== 'other') return [...summary, ['Everyone’s choices', text.choices(room2), 'heart']];
        // An event is described by its manager alone, who sees their own choices here.
        const mine = Object.values(room2.preferences || {}).map((preference) => preference.selections || {});
        for (const [label, key, symbol] of [['Occasion', 'occasion', 'gift'], ['Space', 'space', 'home'], ['Planning help', 'support', 'spark']]) {
            const chosen = [...new Set(mine.flatMap((selections) => selections[key] || []))].join(', ');
            if (chosen) summary.push([label, chosen, symbol]);
        }
        return summary;
    }

    function renderRoomInvitation(room) {
        const guestInvite = room.guestInvite || room.members.find(member => member.id === 'me')?.guest;
        // Only a real host row counts; never fall back to the viewer.
        const host = room.members.find(member => member.host && member.id !== 'me');
        const type = getRoomType(room);
        const members = getRoomMembers(room);
        const joinedMembers = members.filter(member => member.joined);
        const alreadyHappened = room.stage === 'done';
        const facts = [['pin', 'Where', room.area], ['cal', 'When', room.window]].filter(([, , value]) => value);
        return `<div class="page flush invitationPage">
            <section class="rhead invitationHero">
                ${photo(type.ph, {w:1600})}
                <div class="wrap">
                    <div class="row g8 w rv">
                        <a class="chip invitationBack" href="../rooms/rooms.html">${icon('back')}Rooms</a>
                        <span class="chip but">${icon('mail')}Room invitation</span>
                        <span class="chip invitationType">${icon(type.ic)}${escapeHtml(type.short)}</span>
                    </div>
                    <p class="hand invitationGreeting rv mt24">a good plan, with your people.</p>
                    <h1 class="rv mt16">You’re invited.</h1>
                    ${host ? `<p class="invitationHost rv mt24">${renderAvatar(host, 'lg')}<span><b>${escapeHtml(host.name)}</b> saved you a spot.</span></p>` : ''}
                </div>
                <div class="invitationSpark" aria-hidden="true">✦</div>
            </section>
            <div class="wrap invitationContent">
                <div class="invitationGrid">
                    <article class="card invitationTicket rv">
                        <div class="row sp w g16"><span class="cap">Your next Gather</span>${joinedMembers.length ? `<span class="chip mint sm">${icon('users')}${joinedMembers.length} already in</span>` : ''}</div>
                        <h2 class="mt24">${escapeHtml(room.name)}</h2>
                        <p class="mut invitationIntro mt16">${guestInvite ? 'The event plan is set. Join the room to see it and send your RSVP.' : 'A table, a few familiar faces, and a plan you get to make together.'}</p>
                        ${facts.length ? `<div class="invitationFacts mt24">
                            ${facts.map(([symbol, label, value]) => `<div>${icon(symbol)}<span><small>${label}</small><b>${escapeHtml(value)}</b></span></div>`).join('')}
                        </div>` : ''}
                        ${room.note ? `<blockquote class="invitationNote mt24"><span class="hand">a note from the group</span><p>“${escapeHtml(room.note)}”</p></blockquote>` : ''}
                        ${joinedMembers.length ? `<div class="row g16 mt24">${renderAvatarStack(joinedMembers, '', 6)}<span class="sm mut">Good company. One shared plan.</span></div>` : ''}
                    </article>
                    <aside class="invitationActions card cob rv">
                        <span class="chip but sm">${icon('spark')}You’re on the list</span>
                        <h3 class="mt24">Better with<br> you there.</h3>
                        <p class="mt16">${guestInvite ? 'Join the room, see the event plan, and let the manager know if you’re going.' : 'Join the room, add your availability and preferences, then help your friends pick the place.'}</p>
                        <div class="invitationSteps mt24"><span>1</span>Join the room${guestInvite ? '<span>2</span>View the plan<span>3</span>RSVP' : '<span>2</span>Share what works for you<span>3</span>Decide together'}</div>
                        ${alreadyHappened
                            ? `<p class="chip but mt32" role="status">This Gather already happened</p>
                        <a class="btn y blk l mt16" href="../rooms/rooms.html">Back to rooms</a>`
                            : `<button class="btn y blk l mt32" data-act="acceptinvite">Accept invitation ${icon('arrow')}</button>`}
                        <button class="btn o blk mt16" data-act="declineinvite">Decline</button>
                        <p class="xs invitationFootnote mt24">${guestInvite ? 'You can update your RSVP from the room or Final Plan page.' : 'The place is decided together. You’ll add your preferences after joining.'}</p>
                    </aside>
                </div>
            </div>
        </div>`;
    }
    actions.acceptinvite = async (button) => {
        button.disabled = true;
        try {
            if (joinCode) {
                // The join link: join, then open the room itself.
                await gatherPost('/api/rooms/join', { code: joinCode });
                go(roomUrl(currentRoom.id));
                return;
            }
            await repository.post(currentRoom.id, 'accept');
            await reloadRooms();
            renderPage();
            window.scrollTo({top:0, behavior:'instant'});
            const heading = content.querySelector('h1');
            heading.tabIndex = -1;
            heading.focus({preventScroll:true});
        } catch (error) {
            // The room moved on or the invitation was cancelled while this page was open.
            if (error instanceof GatherApiError && [400, 404].includes(error.status)) {
                content.innerHTML = unavailableView();
                return;
            }
            showToast(error instanceof GatherApiError ? error.message : 'Could not join the room. Please try again.');
            if (!(error instanceof GatherApiError)) console.error(error);
            button.disabled = false;
        }
    };
    actions.declineinvite = async (button) => {
        const back = () => go('/pages/rooms/rooms.html');
        // A join link with no invitation behind it: nothing to save, just go back.
        if (joinCode && !rooms.some((room) => room.id === currentRoom.id)) return back();
        button.disabled = true;
        try {
            await repository.post(currentRoom.id, 'decline');
            back();
        } catch (error) {
            showToast(error instanceof GatherApiError ? error.message : 'Could not decline. Please try again.');
            button.disabled = false;
        }
    };
    function roomView(id) {
        const invitedRoom = findRoom(id);
        if (window.GatherRoomActions.isInvitation(invitedRoom)) return renderRoomInvitation(invitedRoom);
        const room2 = findRoom(id),
            target = getRoomType(room2),
            value = window.GatherRoomActions.status(room2),
            si = stageIndex(room2.stage),
            roomMembers = getRoomMembers(room2),
            host = getRoomHost(room2);
        const submittedPreferenceCount = room2.members.filter((member) => member.prefs).length,
            count = room2.members.length,
            percentage = Math.round((submittedPreferenceCount / Math.max(1, roomMembers.filter(member => member.joined).length)) * 100);
        const me = room2.members.find((member) => member.id === 'me');
        const nowRoute = window.GatherRoomActions.destination(value.to);
        const showNextLink = value.to !== 'room/' + room2.id;
        const canRemind = me?.host && ['setup', 'prefs', 'recs'].includes(room2.stage);
        const joinedCount = roomMembers.filter(member => member.joined).length;
        const pendingCount = count - joinedCount;
        return `<div class="page flush">
   <section class="rhead">${photo(target.ph, { w: 1600 })}<div class="wrap"><div class="row g16 w rv"><a class="chip" href="#/rooms" style="background:#ffffff26;color:#fff">${icon('back')}Rooms</a><span class="chip sm" style="background:${target.color};color:#fff">${icon(target.ic)}${target.short}</span>${room2.area ? `<span class="chip sm" style="background:#ffffff26;color:#fff">${icon('pin')}${escapeHtml(room2.area)}</span>` : ''}</div>
     <h1 class="rv mt24" style="--i:1">${escapeHtml(room2.name)}</h1>${room2.note ? `<p class="hand rv mt16" style="--i:2;font-size:2rem;color:var(--but)">“${escapeHtml(room2.note)}”</p>` : ''}
     <div class="row sp w g24 mt32 rv" style="--i:3"><div class="row g16">${renderAvatarStack(roomMembers.filter(member => member.joined), '', 7)}<div><b class="d" style="font-size:1.1rem;display:block">${joinedCount} ${joinedCount === 1 ? 'member' : 'members'}${pendingCount ? ` · ${pendingCount} invited` : ''}</b><span class="sm" style="opacity:.8">Hosted by ${host.id === 'me' ? 'you' : escapeHtml(host.name)} · ${escapeHtml(room2.window)}</span></div></div>${showNextLink ? `<a class="btn y l" href="${nowRoute}">${escapeHtml(value.cta)} ${icon('arrow')}</a>` : ''}</div></div></section>

   <div class="wrap" style="padding:50px 0 100px"><div class="split${room2.type === 'other' && !room2.eventPlan ? ' eventSetup' : ''}">
    <div class="col" style="gap:28px">
     ${room2.eventPlan ? window.GatherEventRsvp.plan(room2) : ''}
     ${room2.type === 'other' ? '' : `<div class="card rv"><div class="row sp"><h3 style="font-size:1.9rem">Where we are</h3><span class="chip but">${escapeHtml(gatherStages[si].label)}</span></div>
      <ol class="rail mt24" style="padding:0">${gatherStages.map((st, index) => `<li class="${index < si ? 'done' : index === si ? 'now' : ''}"><span class="mk">${index < si ? icon('check') : index + 1}</span><div><b>${st.label}</b><small>${st.sub}</small></div></li>`).join('')}</ol></div>`}

     ${room2.type === 'other' ? '' : `<div class="card rv roomPreferenceCard"><div class="row sp w"><div><h3 style="font-size:1.9rem">Who’s added their preferences</h3><p class="sm mut mt8">${submittedPreferenceCount} of ${joinedCount} submitted${pendingCount ? ' · ' + pendingCount + ' awaiting invitation response' : ''}</p></div><div class="ring" data-p="${percentage}" style="--p:0">${renderAvatar(people.me)}</div></div>
      ${prog(percentage, 'cob mt16')}
      <div class="roomPreferenceMembers">${roomMembers.map((member) => `<div class="mem"><span class="av c${member.c} ${member.prefs ? '' : 'pend'}">${window.GatherPage.avatarContent(member)}${member.prefs ? `<span class="atk">${icon('check')}</span>` : ''}</span><div class="roomPreferenceName"><b>${escapeHtml(member.name.split(' ')[0])}</b>${member.host ? ' <span class="chip sm but">host</span>' : ''}<div class="xs mut">${member.prefs ? 'Submitted' : member.joined ? 'Preferences pending' : 'Invitation pending'}</div></div>${canRemind && !member.prefs && member.id.startsWith('u') && member.membershipId ? `<button class="chip sm line" data-act="nudge" data-member="${member.membershipId}" aria-label="Remind ${escapeHtml(member.name)}">Remind</button>` : ''}${member.id === 'me' && !member.prefs ? `<a class="btn s y" href="#/prefs/${room2.id}/1">Add yours</a>` : ''}</div>`).join('')}</div>
     </div>

     <div class="constraint rv"><div class="row sp"><h3 style="font-size:1.6rem">What the group has so far</h3><span class="chip sm ink">${submittedPreferenceCount} of ${joinedCount} counted</span></div><p class="sm mut mt8">Gather combines these into hard limits and soft wishes.</p><div class="mt16">${constraintsFor(
 room2
)
     .map(
     (color) =>
         `<div class="k"><span class="row g8 mut">${icon(color[2])}${color[0]}</span><b class="d" style="font-size:1.15rem;text-align:right">${escapeHtml(color[1])}</b></div>`
 )
             .join('')}</div></div>`}
    </div>

    <div class="col" style="gap:28px;position:sticky;top:90px">
     ${meetCard(room2)}
     ${!me?.guest ? window.GatherMessages.card(room2) : ''}
     ${window.GatherEventRsvp.card(room2)}
     <div class="card cob rv" style="rotate:1.2deg"><span class="cap" style="opacity:.8">Next action</span><h3 style="font-size:2rem;margin:10px 0 8px">${escapeHtml(value.text)}</h3>${showNextLink ? `<a class="btn y blk mt16" href="${nowRoute}">${escapeHtml(value.cta)} ${icon('arrow')}</a>` : ''}</div>
     <div class="card rv"><div class="row sp"><h3>Invitations</h3>${me?.host ? `<a class="link sm" href="#/invite/${room2.id}">${room2.eventPlan ? 'Invite guests' : 'Invite more'}</a>` : ''}</div><div class="mt16 col" style="gap:4px">${roomMembers
             .filter((member) => member.id !== 'me')
             .slice(0, 4)
             .map(
     (member) =>
         `<div class="mem">${renderAvatar(member, 'sm')}<span style="flex:1">${escapeHtml(member.name)}</span><span class="chip sm ${member.joined ? 'mint' : 'line'}">${member.joined ? 'Joined' : 'Pending'}</span></div>`
 )
             .join(
     ''
 )}</div>${room2.joinCode ? `<div class="row g8 mt16" style="background:var(--fog);border-radius:16px;padding:12px 14px">${icon('link')}<span class="sm" style="flex:1">Invite link</span><button data-act="copylink" class="chip sm" aria-label="Copy invite link">${icon('copy')}</button></div>` : ''}</div>
     ${isRoomManager(room2) ? `<div class="card flat rv"><h4>Room manager</h4><div class="row g8 w mt16"><a class="btn s w" href="#/invite/${room2.id}">Edit members</a></div></div>` : ''}
    </div></div></div></div>`;
    }

    function meetCard(room2) {
        const member = room2.meet || {};
        if (!member.on && (!isRoomManager(room2) || room2.adminStatus || room2.stage === "done")) return "";
        if (!member.on)
            return `<div class="meet rv"><span class="cap" style="opacity:.7">Meet online</span><h3 style="font-size:1.8rem;margin:10px 0">Plan it on a call?</h3><p class="sm" style="opacity:.75">Add a quick meeting for the group — date, time and one link.</p><button class="btn y mt16" data-act="addmeet" data-r="${room2.id}">${icon('video')}Schedule a meeting</button></div>`;
        const roomMembers = getRoomMembers(room2).slice(0, 4);
        const availability = {
            early: 'Join from 15 minutes before the meeting',
            open: 'Sign in to the provider if prompted',
            unavailable: 'The protected Jitsi server is unavailable',
            ended: 'This meeting has ended'
        };
        const caption = member.managed ? 'Jitsi Meet · ' + (availability[member.jitsiAvailability] || 'Check availability') : member.link;
        const canJoin = !room2.adminStatus && (!member.managed || !['unavailable', 'ended'].includes(member.jitsiAvailability));
        return `<div class="meet rv"><div class="row sp"><span class="chip mint sm"><span class="dot live"></span>Meet online</span>${isRoomManager(room2) && !room2.adminStatus ? '<button data-act="addmeet" aria-label="Edit meeting">' + icon('video') + '</button>' : ''}</div>
   <h3 style="font-size:1.9rem;margin:14px 0 4px">${escapeHtml(member.date)} · ${escapeHtml(member.time)}</h3><p class="sm" style="opacity:.7">${icon('link')} ${escapeHtml(caption)}</p>
   <div class="grid g2 mt16" style="gap:8px">${roomMembers.map((preference, index) => `<div class="vtile ${index === 0 ? 'pulse' : ''}">${renderAvatar(preference, 'lg')}<span class="xs" style="position:absolute;left:10px;bottom:8px;opacity:.8">${escapeHtml(preference.name.split(' ')[0])}</span></div>`).join('')}</div>
   <div class="row sp mt16"><span class="sm" style="opacity:.75">${getRoomMembers(room2).length} invited</span><button class="btn y" data-act="joinmeet" ${canJoin ? "" : "disabled"}>${icon('video')}Join meeting</button></div></div>`;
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

    function openModal(markup) {
        closeModal();
        returnFocus = document.activeElement;
        const scrim = document.createElement('div');
        scrim.className = 'scrim';
        scrim.innerHTML =
            '<div class="modal" role="dialog" aria-modal="true" aria-labelledby="meetingHeading">' +
            markup +
            '</div>';
        scrim.addEventListener('click', (event) => {
            if (event.target === scrim || event.target.closest('[data-close]'))
                closeModal();
        });
        document.body.append(scrim);
        document.body.style.overflow = 'hidden';
        scrim.querySelector('input,button')?.focus();
        return scrim;
    }

    function addOnlineMeeting() {
        return meetingDialog();
    }

    async function joinOnlineMeeting(button) {
        if (currentRoom.meet?.managed) return joinJitsi(button);
        const value = currentRoom.meet?.link;
        if (!value || value.includes('meet.gather.app')) {
            if (isRoomManager(currentRoom)) meetingDialog();
            else showToast("The meeting link is unavailable.");
            return;
        }
        try {
            const link = new URL(value);
            if (link.protocol !== 'https:') throw Error();
            window.open(link.href, '_blank', 'noopener,noreferrer');
        } catch {
            showToast('Add a valid meeting link first');
        }
    }

    async function joinJitsi(button) {
        button.disabled = true;
        try {
            const response = await fetch('/api/rooms/' + encodeURIComponent(currentRoom.id) + '/meeting/jitsi', {
                cache: 'no-store', headers: {Accept: 'application/json', 'X-Requested-With': 'XMLHttpRequest'}
            });
            const result = await response.json().catch(() => ({}));
            if (!response.ok) throw new Error(result.detail || 'This Jitsi meeting is unavailable. Refresh the room or sign in again.');
            const url = new URL(result.url);
            if (url.protocol !== 'https:' || url.origin === location.origin) throw new Error('The Jitsi server is unavailable.');
            const scrim = openModal('<div class="row sp"><h3 id="meetingHeading">Jitsi Meet</h3><button class="chip" data-close aria-label="Close">Close</button></div>' +
                '<p class="sm mt8">Sign in to the meeting provider if prompted. Allow camera and microphone access to speak or share video. You can join muted.</p>' +
                '<p class="sm mt8">If sign-in is blocked, or permissions or the call fail, open Jitsi in its own tab and check your browser permissions.</p>' +
                '<a class="btn w mt16" data-jitsi-link target="_blank" rel="noopener noreferrer">Open Jitsi in a new tab</a>');
            scrim.querySelector('[data-jitsi-link]').href = url.href;
            const frame = document.createElement('iframe');
            frame.title = 'Jitsi Meet video call';
            frame.className = 'mt16';
            frame.style.cssText = 'display:block;width:100%;height:min(56vh,480px);border:0';
            frame.referrerPolicy = 'no-referrer';
            frame.setAttribute('sandbox', 'allow-scripts allow-same-origin allow-forms allow-popups');
            frame.allow = 'camera; microphone; fullscreen; display-capture';
            frame.src = url.href;
            scrim.querySelector('.modal').append(frame);
        } catch (error) {
            showToast(error.message || 'Could not reach the video meeting.');
        } finally {
            button.disabled = false;
        }
    }

    async function handleCopylink() {
        // Only the manager receives joinCode from /api/rooms.
        if (!currentRoom.joinCode) return showToast('Only the room manager can share the invite link');
        const link = new URL('/pages/room/room.html', location.origin);
        link.searchParams.set('join', currentRoom.joinCode);
        try {
            await navigator.clipboard.writeText(link.href);
            showToast('Invite link copied');
        } catch {
            openModal(
                '<h3 id="meetingHeading">Invite link</h3><input class="in mt16" readonly value="' +
                    escapeHtml(link.href) +
                    '"><button class="btn mt16" data-close>Close</button>'
            );
        }
    }

    async function nudgeMember(button) {
        button.disabled = true;
        try {
            await repository.post(currentRoom.id, 'members/' + encodeURIComponent(button.dataset.member) + '/remind');
            button.textContent = 'Sent';
            showToast('Reminder sent');
        } catch (error) {
            button.disabled = false;
            showToast(error.message || 'Couldn’t send the reminder. Try again.');
        }
    }

    function configurePageHelpers() {
/* ================= GATHER — core ================= */
        escapeHtml = window.GatherPage.escape;

        clamp = (value, minimum, maximum) => Math.max(minimum, Math.min(maximum, value));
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

        renderAvatar = window.GatherPage.avatar;

        renderAvatarStack = window.GatherPage.avatarStack;

        getRoomType = (room2) => gatherTypes[room2.type] || gatherTypes.other;

        getRoomHost = (room2) => room2.members.find((member) => member.host) || room2.members[0];

        isRoomManager = (room2) => {
            const host = getRoomHost(room2);
            return host && host.id === 'me';
        };

        getRoomMembers = (room2) => room2.members.map((member) => ({ ...person(member.id), ...member }));

        stageIndex = (key) =>
            Math.max(
                0,
                gatherStages.findIndex((stage) => stage.k === key)
            );

        findRoom = (id) => rooms.find((room) => room.id === id) || currentRoom;

        prog = (percent, classes = '') =>
            `<div class="prog ${classes}" role="progressbar" aria-label="Preferences submitted" aria-valuemin="0" aria-valuemax="100" aria-valuenow="${percent}"><i data-w="${percent}"></i></div>`;
    }

    function configurePageRendering() {

        renderPage = () => {
            if (currentRoom.adminStatus === 'Suspended') {
                content.innerHTML = '<div class="page wrap"><h1>This room is suspended</h1><p class="mut mt16">The room is unavailable while it is under admin review.</p><a class="btn mt24" href="../rooms/rooms.html">Back to rooms</a></div>';
                return;
            }
            content.innerHTML = roomView(currentRoom.id);
            content.classList.add('roomBody');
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
                .querySelectorAll('[data-p]')
                .forEach((node) => node.style.setProperty('--p', node.dataset.p));
        };

        meetingDialog = () => {
            const meeting = currentRoom.meet || {};
            const date =
                meeting.dateISO ||
                new Intl.DateTimeFormat('en-CA', {
                    timeZone: 'Asia/Amman',
                    year: 'numeric',
                    month: '2-digit',
                    day: '2-digit'
                }).format(new Date());
            const demo = meeting.link?.includes('meet.gather.app');
            const jitsi = meeting.canScheduleJitsi;
            const scrim =
                openModal(`<div class="row sp"><h3 id="meetingHeading">${meeting.on ? 'Edit meeting' : 'Schedule a meeting'}</h3><button class="chip" data-close aria-label="Close">${icon('x')}</button></div>
   <form id="meetingForm" class="mt24">
    <label class="field"><span>Date</span><input class="in" id="meetingDate" type="date" value="${escapeHtml(date)}" required></label>
    <label class="field"><span>Time</span><input class="in" id="meetingTime" type="time" value="${escapeHtml(meeting.time24 || '20:30')}" required></label>
    ${jitsi ? '<label class="field"><span>Provider</span><select class="in" id="meetingProvider"><option value="external">Existing HTTPS link</option><option value="jitsi">Jitsi Meet</option></select></label>' : ''}
    <label class="field" id="meetingLinkField"><span>Meeting link</span><input class="in" id="meetingURL" type="url" placeholder="https://meet.google.com/..." value="${escapeHtml(demo ? '' : meeting.link || '')}" required></label>
    <p class="sm mut">Use a protected meeting at your provider. Gather controls access from this room. The provider controls who can enter the call.</p><p id="meetingError" class="roomError" role="alert"></p>
    <button class="btn y blk mt24" type="submit">Save meeting ${icon('check')}</button>
    ${meeting.on ? '<button class="btn w mt8" type="button" id="cancelMeeting">Cancel meeting</button>' : ''}
   </form>`);
            const provider = scrim.querySelector('#meetingProvider');
            if (provider && (meeting.managed || !meeting.on)) provider.value = 'jitsi';
            const linkInput = scrim.querySelector('#meetingURL');
            const updateProvider = () => {
                const managed = provider?.value === 'jitsi';
                linkInput.required = !managed;
                linkInput.disabled = managed;
                scrim.querySelector('#meetingLinkField').style.display = managed ? "none" : "";
            };
            provider?.addEventListener('change', updateProvider);
            updateProvider();
            const cancel = scrim.querySelector('#cancelMeeting');
            cancel?.addEventListener('click', async () => {
                if (!await window.gatherConfirm({
                    title: 'Cancel this meeting?', text: 'Gather will remove access from this room. End any active call in the meeting provider.',
                    confirm: 'Cancel meeting', keep: 'Keep meeting'
                })) return;
                cancel.disabled = true;
                try {
                    await repository.post(currentRoom.id, 'meeting/clear', {version: currentRoom.version});
                    await reloadRooms();
                    closeModal();
                    renderPage();
                    showToast('Meeting canceled');
                } catch (error) {
                    scrim.querySelector('#meetingError').textContent = error.message || 'Could not cancel the meeting.';
                    cancel.disabled = false;
                }
            });
            scrim.querySelector('#meetingForm').addEventListener('submit', async (event) => {
                event.preventDefault();
                const error = scrim.querySelector('#meetingError');
                const input = scrim.querySelector('#meetingURL');
                const managed = provider?.value === "jitsi";
                let link;
                try {
                    if (!managed) {
                        link = new URL(input.value.trim());
                        if (link.protocol !== 'https:' || link.hostname === 'meet.gather.app') throw Error();
                    }
                } catch {
                    error.textContent = 'Enter a valid HTTPS link for your meeting.';
                    input.focus();
                    return;
                }
                const dateISO = scrim.querySelector('#meetingDate').value,
                    time24 = scrim.querySelector('#meetingTime').value;
                const parsed = new Date(dateISO + 'T' + time24 + ':00');
                if (Number.isNaN(+parsed)) {
                    error.textContent = 'Choose a date and time.';
                    return;
                }
                const button = scrim.querySelector('[type=submit]');
                button.disabled = true;
                try {
                    // The date and time are Amman time; the server stores UTC.
                    await repository.post(currentRoom.id, managed ? 'meeting/jitsi' : 'meeting', { at: dateISO + 'T' + time24, link: link?.href, version: currentRoom.version });
                    await reloadRooms();
                    closeModal();
                    renderPage();
                    showToast('Meeting saved to the room');
                } catch (event2) {
                    if (!(event2 instanceof GatherApiError)) console.error(event2);
                    error.textContent = event2 instanceof GatherApiError ? event2.message : 'Meeting could not be saved. Please try again.';
                    button.disabled = false;
                }
            });
        };

        actions.addmeet = addOnlineMeeting;

        actions.joinmeet = joinOnlineMeeting;

        actions.copylink = handleCopylink;

        actions.nudge = nudgeMember;

        renderPage();
    }

    content.addEventListener('click', (event) => {
        if (event.target.closest('[data-retry]')) return initializePage();
        const button = event.target.closest('[data-act]');
        if (button && !button.disabled) actions[button.dataset.act]?.(button);
    });
    initializePage();
})();
