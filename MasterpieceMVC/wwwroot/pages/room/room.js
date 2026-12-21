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
    const pageState = { me: {} };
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
            '<div class="bar"><a class="brand" href="/"><span class="mark"><i></i><i></i><i></i></span>Gather</a><div class="nav-links"><a href="../dashboard/dashboard.html">Dashboard</a><a class="on" aria-current="page" href="../rooms/rooms.html">Rooms</a><a href="../archive/archive.html">Archive</a><a href="../profile/profile.html">Profile</a></div><span style="width:8px"></span><button class="bell" type="button" aria-label="Notifications"><svg class="ic " viewBox="0 0 24 24" aria-hidden="true"><path d="M6 16.5V11a6 6 0 1 1 12 0v5.5l1.5 2h-15z"/><path d="M10 21h4"/></svg><s></s></button><a class="btn s" href="../create/create.html"><svg class="ic " viewBox="0 0 24 24" aria-hidden="true"><path d="M12 5v14M5 12h14"/></svg>New Gather</a><a href="../profile/profile.html" style="padding:0"><span class="av c0">' + (window.gatherCurrentUser?.initials || '') + '</span></a></div>';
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

    function memberAvatarImage(member) {
        const avatar = member.avatar || (member.id === 'me' ? window.gatherCurrentUser?.avatar : null);
        return avatar
            ? `<img src="${escapeHtml(avatar)}" alt="" style="width:100%;height:100%;object-fit:cover;border-radius:inherit">`
            : escapeHtml(initials(member.name));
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
                '<div class="page wrap"><h2>Gather room</h2><p class="mt16" role="alert">We couldn’t load this room.</p><button class="btn mt24" data-retry>Try again</button></div>';
        }
    }
    // Page-local values are assigned by startup sections in their original order.
    let queryElement, queryElements, escapeHtml, initials;
    let clamp, getPageContent, iconPaths, icon;
    let photoCatalog, fallbackArtwork, unsplashUrl, person;
    let renderAvatar, renderAvatarStack, createMemberRecord, getRoomType;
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

    // Only submitted answers reach this page (the server leaves drafts out), so an empty value means
    // "nobody asked for this", not "unknown". Shared free days are calculated with the top 3, not here.
    function constraintsFor(room2) {
        const preferences = Object.values(room2.preferences || {});
        const submitted = (room2.members || []).filter(member => member.joined && member.prefs).length;
        const waiting = 'Waiting for preferences';
        const choices = key => [...new Set(preferences.flatMap(pref => pref.selections?.[key] || []))].join(', ');
        const budgets = preferences.map(pref => Number(pref.budget)).filter(value => value > 0);
        const place = room2.area || (room2.type === 'tourism' ? room2.region || 'Anywhere in Jordan' : room2.city ? 'Anywhere in ' + room2.city : '');
        const summary = [
            ['Planning window', room2.window, 'cal'],
            ['Days everyone is free', submitted ? 'Worked out when the top 3 is built' : waiting, 'clock'],
            ['Lowest submitted budget', budgets.length ? Math.min(...budgets) + ' JD each' : waiting, 'wallet'],
            ['Room area', place, 'pin']
        ].filter(([, value]) => value);
        const groups = room2.type === 'other' ? [['Occasion','occasion','gift'],['Space','space','home'],['Planning help','support','spark']] :
            room2.type === 'activity' ? [['Activity','act','run'],['Setting','inout','sun'],['Intensity','level','flag']] :
            room2.type === 'tourism' ? [['Interests','kind','star'],['Duration','len','clock'],['Walking','walk','run']] :
            [['Cuisine','cuisine','food'],['Atmosphere','mood','heart'],['Dietary needs','diet','food']];
        for (const [label, key, symbol] of groups)
            summary.push([label, choices(key) || (!submitted ? waiting : key === 'diet' ? 'No dietary requirements' : 'No preference given'), symbol]);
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
   <section class="rhead">${photo(target.ph, { w: 1600 })}<div class="wrap"><div class="row g16 w rv"><a class="chip" href="#/rooms" style="background:#ffffff26;color:#fff">${icon('back')}Rooms</a><span class="chip sm" style="background:${target.color};color:#fff">${icon(target.ic)}${target.short}</span><span class="chip sm" style="background:#ffffff26;color:#fff">${icon('pin')}${escapeHtml(room2.area)}</span></div>
     <h1 class="rv mt24" style="--i:1">${escapeHtml(room2.name)}</h1>${room2.note ? `<p class="hand rv mt16" style="--i:2;font-size:2rem;color:var(--but)">“${escapeHtml(room2.note)}”</p>` : ''}
     <div class="row sp w g24 mt32 rv" style="--i:3"><div class="row g16">${renderAvatarStack(roomMembers.filter(member => member.joined), '', 7)}<div><b class="d" style="font-size:1.1rem;display:block">${joinedCount} ${joinedCount === 1 ? 'member' : 'members'}${pendingCount ? ` · ${pendingCount} invited` : ''}</b><span class="sm" style="opacity:.8">Hosted by ${host.id === 'me' ? 'you' : escapeHtml(host.name)} · ${escapeHtml(room2.window)}</span></div></div>${showNextLink ? `<a class="btn y l" href="${nowRoute}">${escapeHtml(value.cta)} ${icon('arrow')}</a>` : ''}</div></div></section>

   <div class="wrap" style="padding:50px 0 100px"><div class="split">
    <div class="col" style="gap:28px">
     ${room2.eventPlan ? window.GatherEventRsvp.plan(room2) : ''}
     ${room2.type === 'other' ? '' : `<div class="card rv"><div class="row sp"><h3 style="font-size:1.9rem">Where we are</h3><span class="chip but">${escapeHtml(gatherStages[si].label)}</span></div>
      <ol class="rail mt24" style="padding:0">${gatherStages.map((st, index) => `<li class="${index < si ? 'done' : index === si ? 'now' : ''}"><span class="mk">${index < si ? icon('check') : index + 1}</span><div><b>${st.label}</b><small>${st.sub}</small></div></li>`).join('')}</ol></div>`}

     ${room2.type === 'other' ? '' : `<div class="card rv roomPreferenceCard"><div class="row sp w"><div><h3 style="font-size:1.9rem">Who’s added their preferences</h3><p class="sm mut mt8">${submittedPreferenceCount} of ${joinedCount} submitted${pendingCount ? ' · ' + pendingCount + ' awaiting invitation response' : ''}</p></div><div class="ring" data-p="${percentage}" style="--p:0">${renderAvatar(people.me)}</div></div>
      ${prog(percentage, 'cob mt16')}
      <div class="roomPreferenceMembers">${roomMembers.map((member) => `<div class="mem"><span class="av c${member.c} ${member.prefs ? '' : 'pend'}">${memberAvatarImage(member)}${member.prefs ? `<span class="atk">${icon('check')}</span>` : ''}</span><div class="roomPreferenceName"><b>${escapeHtml(member.name.split(' ')[0])}</b>${member.host ? ' <span class="chip sm but">host</span>' : ''}<div class="xs mut">${member.prefs ? 'Submitted' : member.joined ? 'Preferences pending' : 'Invitation pending'}</div></div>${canRemind && !member.prefs && member.id.startsWith('u') && member.membershipId ? `<button class="chip sm line" data-act="nudge" data-member="${member.membershipId}" aria-label="Remind ${escapeHtml(member.name)}">Remind</button>` : ''}${member.id === 'me' && !member.prefs ? `<a class="btn s y" href="#/prefs/${room2.id}/1">Add yours</a>` : ''}</div>`).join('')}</div>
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
 )}</div>${!me?.guest ? `<div class="row g8 mt16" style="background:var(--fog);border-radius:16px;padding:12px 14px">${icon('link')}<span class="sm" style="flex:1">gather.app/join/${room2.id}</span><button data-act="copylink" class="chip sm" aria-label="Copy invite link">${icon('copy')}</button></div>` : ''}</div>
     ${isRoomManager(room2) ? `<div class="card flat rv"><h4>Room manager</h4><div class="row g8 w mt16"><a class="btn s w" href="#/invite/${room2.id}">Edit members</a><button class="btn s ghost" data-act="soon" data-msg="Prototype — room settings">Room settings</button></div></div>` : ''}
    </div></div></div></div>`;
    }

    function meetCard(room2) {
        const member = room2.meet || {};
        if (!member.on)
            return `<div class="meet rv"><span class="cap" style="opacity:.7">Meet online</span><h3 style="font-size:1.8rem;margin:10px 0">Plan it on a call?</h3><p class="sm" style="opacity:.75">Add a quick meeting for the group — date, time and one link.</p><button class="btn y mt16" data-act="addmeet" data-r="${room2.id}">${icon('video')}Schedule a meeting</button></div>`;
        const roomMembers = getRoomMembers(room2).slice(0, 4);
        return `<div class="meet rv"><div class="row sp"><span class="chip mint sm"><span class="dot live"></span>Meet online</span><button data-act="addmeet" data-r="${room2.id}" aria-label="Edit meeting">${icon('video')}</button></div>
   <h3 style="font-size:1.9rem;margin:14px 0 4px">${escapeHtml(member.date)} · ${escapeHtml(member.time)}</h3><p class="sm" style="opacity:.7">${icon('link')} ${escapeHtml(member.link)}</p>
   <div class="grid g2 mt16" style="gap:8px">${roomMembers.map((preference, index) => `<div class="vtile ${index === 0 ? 'pulse' : ''}">${renderAvatar(preference, 'lg')}<span class="xs" style="position:absolute;left:10px;bottom:8px;opacity:.8">${preference.name.split(' ')[0]}</span></div>`).join('')}</div>
   <div class="row sp mt16"><span class="sm" style="opacity:.75">${getRoomMembers(room2).length} invited</span><button class="btn y" data-act="joinmeet">${icon('video')}Join meeting</button></div></div>`;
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

    function joinOnlineMeeting() {
        const value = currentRoom.meet?.link;
        if (!value || value.includes('meet.gather.app')) {
            meetingDialog();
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

    function handlePrototypeAction() {
        return showToast('Prototype — room settings');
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
        iconPaths = {
            cal: '<rect x="3" y="4.5" width="18" height="16" rx="3"/><path d="M8 2.5v4M16 2.5v4M3 10h18"/>',
            wallet: '<path d="M3 7.5A2.5 2.5 0 0 1 5.5 5H19a2 2 0 0 1 2 2v2"/><path d="M3 7.5V17a2.5 2.5 0 0 0 2.5 2.5H19a2 2 0 0 0 2-2V10a1 1 0 0 0-1-1H5.5A2.5 2.5 0 0 1 3 6.5"/><circle cx="16.5" cy="14" r="1.2"/>',
            spark: '<path d="M12 3l2.1 5.9L20 11l-5.9 2.1L12 19l-2.1-5.9L4 11l5.9-2.1z"/>',
            check: '<path d="M5 12.5l4.5 4.5L19 7.5"/>',
            x: '<path d="M6 6l12 12M18 6L6 18"/>',
            pin: '<path d="M12 21s7-6.2 7-11.5a7 7 0 1 0-14 0C5 14.8 12 21 12 21z"/><circle cx="12" cy="9.5" r="2.5"/>',
            clock: '<circle cx="12" cy="12" r="9"/><path d="M12 7v5l3.5 2"/>',
            users: '<circle cx="9" cy="8" r="3.5"/><path d="M2.5 20c.6-3.6 3.2-5.5 6.5-5.5s5.9 1.9 6.5 5.5"/><path d="M16 4.7a3.5 3.5 0 0 1 0 6.6M18 14.8c2 .6 3.2 2.3 3.5 5.2"/>',
            vote: '<path d="M4 12l3-8h10l3 8v7a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1z"/><path d="M4 12h5l1 2h4l1-2h5"/><path d="M9 8.5l2 2 4-4"/>',
            camera: '<path d="M4 8h3l1.5-2.5h7L17 8h3a1 1 0 0 1 1 1v9a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V9a1 1 0 0 1 1-1z"/><circle cx="12" cy="13" r="3.8"/>',
            video: '<rect x="2.5" y="6" width="13" height="12" rx="3"/><path d="M15.5 10.5l6-3.5v10l-6-3.5"/>',
            link: '<path d="M10 14a4.5 4.5 0 0 0 6.4 0l3-3a4.5 4.5 0 0 0-6.4-6.4l-1 1"/><path d="M14 10a4.5 4.5 0 0 0-6.4 0l-3 3a4.5 4.5 0 0 0 6.4 6.4l1-1"/>',
            bell: '<path d="M6 16.5V11a6 6 0 1 1 12 0v5.5l1.5 2h-15z"/><path d="M10 21h4"/>',
            heart: '<path d="M12 20s-8-4.8-8-10.5A4.5 4.5 0 0 1 12 7a4.5 4.5 0 0 1 8 2.5C20 15.2 12 20 12 20z"/>',
            search: '<circle cx="11" cy="11" r="6.5"/><path d="M16 16l4.5 4.5"/>',
            plus: '<path d="M12 5v14M5 12h14"/>',
            arrow: '<path d="M5 12h14M13 6l6 6-6 6"/>',
            back: '<path d="M19 12H5M11 6l-6 6 6 6"/>',
            star: '<path d="M12 3.5l2.6 5.4 5.9.8-4.3 4.1 1 5.9L12 17l-5.2 2.7 1-5.9L3.5 9.7l5.9-.8z"/>',
            lock: '<rect x="4.5" y="10.5" width="15" height="10" rx="3"/><path d="M8 10.5V8a4 4 0 0 1 8 0v2.5"/>',
            gift: '<rect x="3.5" y="9" width="17" height="11" rx="2"/><path d="M12 9v11M3.5 13h17M12 9c-3 0-5-1-5-3a2 2 0 0 1 3.5-1.3C11.5 6 12 9 12 9zM12 9c3 0 5-1 5-3a2 2 0 0 0-3.5-1.3C12.5 6 12 9 12 9z"/>',
            map: '<path d="M9 4L3 6.5v13.5l6-2.5 6 2.5 6-2.5V4l-6 2.5z"/><path d="M9 4v13.5M15 6.5V20"/>',
            compass: '<circle cx="12" cy="12" r="9"/><path d="M15.5 8.5l-2 5-5 2 2-5z"/>',
            home: '<path d="M3.5 11L12 4l8.5 7"/><path d="M5.5 9.5V20h13V9.5"/>',
            food: '<path d="M7 3v8M4.5 3v5a2.5 2.5 0 0 0 5 0V3M7 11v10M17 21V3c-2.5 1-4 4-4 8h4"/>',
            run: '<circle cx="14.5" cy="5" r="2"/><path d="M7 21l3.5-7 3 2.5L15 21M8 11l3-3 3.5 1.5 2.5 4M10.5 14l-1-3.5"/>',
            bank: '<path d="M3 10l9-6 9 6M5 10v9M9.5 10v9M14.5 10v9M19 10v9M3 20h18"/>',
            user: '<circle cx="12" cy="8" r="4"/><path d="M4 21c.7-4 3.8-6 8-6s7.3 2 8 6"/>',
            gear: '<circle cx="12" cy="12" r="3"/><path d="M12 2.5v3M12 18.5v3M2.5 12h3M18.5 12h3M5.3 5.3l2.1 2.1M16.6 16.6l2.1 2.1M18.7 5.3l-2.1 2.1M7.4 16.6l-2.1 2.1"/>',
            flag: '<path d="M5 21V4M5 4h11l-2 4 2 4H5"/>',
            chart: '<path d="M4 20V10M10 20V4M16 20v-8M22 20H2"/>',
            grid: '<rect x="3.5" y="3.5" width="7" height="7" rx="2"/><rect x="13.5" y="3.5" width="7" height="7" rx="2"/><rect x="3.5" y="13.5" width="7" height="7" rx="2"/><rect x="13.5" y="13.5" width="7" height="7" rx="2"/>',
            upload: '<path d="M12 16V4M7 9l5-5 5 5M4 16v3a1 1 0 0 0 1 1h14a1 1 0 0 0 1-1v-3"/>',
            trash: '<path d="M4 7h16M9 7V4h6v3M6 7l1 13h10l1-13"/>',
            eye: '<path d="M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7S2 12 2 12z"/><circle cx="12" cy="12" r="3"/>',
            copy: '<rect x="8.5" y="8.5" width="12" height="12" rx="3"/><path d="M15.5 8.5V6a2 2 0 0 0-2-2H6a2 2 0 0 0-2 2v7.5a2 2 0 0 0 2 2h2.5"/>',
            tag: '<path d="M3 12.5V4h8.5L21 13.5 13.5 21z"/><circle cx="7.5" cy="8.5" r="1.3"/>',
            mic: '<rect x="9" y="3" width="6" height="11" rx="3"/><path d="M5.5 11a6.5 6.5 0 0 0 13 0M12 17.5V21"/>',
            mail: '<rect x="3" y="5" width="18" height="14" rx="3"/><path d="M3.5 7l8.5 6 8.5-6"/>',
            ext: '<path d="M14 4h6v6M20 4l-9 9M18 14v5a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V7a1 1 0 0 1 1-1h5"/>',
            mountain: '<path d="M2.5 20L9 8l4 7 2.5-4 6 9z"/>',
            sun: '<circle cx="12" cy="12" r="4"/><path d="M12 2.5v2.5M12 19v2.5M2.5 12H5M19 12h2.5M5.3 5.3l1.8 1.8M16.9 16.9l1.8 1.8M18.7 5.3l-1.8 1.8M7.1 16.9l-1.8 1.8"/>',
            moon: '<path d="M20 14.5A8.5 8.5 0 0 1 9.5 4 8.5 8.5 0 1 0 20 14.5z"/>',
            ticket: '<path d="M3 8a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2v2a2 2 0 0 0 0 4v2a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-2a2 2 0 0 0 0-4z"/><path d="M14 6v12" stroke-dasharray="2 3"/>',
            shield: '<path d="M12 3l8 3v6c0 5-3.5 8-8 9-4.5-1-8-4-8-9V6z"/>',
            dots: '<circle cx="5" cy="12" r="1.3"/><circle cx="12" cy="12" r="1.3"/><circle cx="19" cy="12" r="1.3"/>',
            shuffle:
                '<path d="M3 7h3c4 0 5 10 9 10h6M3 17h3c1.4 0 2.4-1.4 3.2-3M15 7h6M18 4l3 3-3 3M18 14l3 3-3 3"/>'
        };

        icon = (iconName, className = '') =>
            `<svg class="ic ${className}" viewBox="0 0 24 24" aria-hidden="true">${iconPaths[iconName] || ''}</svg>`;
    }

    function configurePhotoCatalog() {

            /* ---------- photography ---------- */
            /* [unsplash id, scene, g1, g2] — hotlinked; every photo has a drawn fallback so nothing ever looks broken */
        photoCatalog = projectData.photos;

        fallbackArtwork = {
            sunset: '<circle cx="270" cy="150" r="46" fill="#fff" opacity=".85"/><path d="M0 190c60-30 110-14 170-4s150-34 230-8v122H0z" fill="#000" opacity=".16"/><path d="M0 230c80-26 140-8 210-2s130-20 190-6v78H0z" fill="#000" opacity=".26"/><g fill="#000" opacity=".3"><rect x="60" y="214" width="14" height="22"/><rect x="80" y="206" width="12" height="30"/><rect x="250" y="220" width="16" height="20"/></g>',
            hills: '<circle cx="310" cy="70" r="30" fill="#fff" opacity=".6"/><path d="M-10 240L100 90l70 100 60-70 190 140z" fill="#fff" opacity=".28"/><path d="M-10 270L70 160l60 70 70-90 120 140z" fill="#000" opacity=".2"/><path d="M60 280c60-30 40-60 100-80" stroke="#fff" stroke-width="5" fill="none" stroke-dasharray="8 10" opacity=".7"/><circle cx="162" cy="198" r="7" fill="#fff"/>',
            forest: '<g fill="#000" opacity=".22"><path d="M40 300l30-130 30 130zM110 300l34-160 34 160zM190 300l28-120 28 120zM260 300l36-170 36 170z"/></g><g fill="#fff" opacity=".22"><path d="M10 300l26-100 26 100zM330 300l24-90 24 90z"/></g><circle cx="330" cy="60" r="26" fill="#fff" opacity=".55"/>',
            desert: '<circle cx="90" cy="90" r="34" fill="#fff" opacity=".7"/><path d="M-10 250c80-70 150-30 220-10s140-40 200-10v80H-10z" fill="#000" opacity=".18"/><path d="M-10 290c90-40 160-10 240 0s120-20 180 0v30H-10z" fill="#000" opacity=".3"/><path d="M230 250v-70c0-30 50-30 50 0v70z" fill="#000" opacity=".25"/>',
            night: '<g fill="#fff"><circle cx="60" cy="50" r="2"/><circle cx="140" cy="90" r="3"/><circle cx="250" cy="40" r="2"/><circle cx="330" cy="100" r="2.5"/><circle cx="200" cy="60" r="1.5"/><circle cx="90" cy="130" r="1.5"/></g><circle cx="300" cy="60" r="22" fill="#fff" opacity=".85"/><path d="M-10 260c90-50 190-20 260-10s110-20 160 0v60H-10z" fill="#000" opacity=".4"/><path d="M120 250l16-34 16 34z" fill="#ffb347"/>',
            ruins: '<g fill="#fff" opacity=".42"><rect x="50" y="110" width="26" height="150"/><rect x="110" y="110" width="26" height="150"/><rect x="170" y="110" width="26" height="150"/><rect x="230" y="110" width="26" height="150"/><rect x="290" y="110" width="26" height="150"/></g><g fill="#fff" opacity=".6"><rect x="40" y="96" width="46" height="14" rx="3"/><rect x="100" y="96" width="46" height="14" rx="3"/><rect x="160" y="96" width="46" height="14" rx="3"/><rect x="220" y="96" width="46" height="14" rx="3"/><rect x="280" y="96" width="46" height="14" rx="3"/></g><rect x="0" y="260" width="400" height="40" fill="#000" opacity=".22"/>',
            city: '<g fill="#000" opacity=".22"><rect x="20" y="150" width="46" height="150"/><rect x="74" y="110" width="40" height="190"/><rect x="122" y="170" width="52" height="130"/><rect x="182" y="90" width="38" height="210"/><rect x="228" y="140" width="56" height="160"/><rect x="292" y="120" width="44" height="180"/><rect x="344" y="180" width="50" height="120"/></g><g fill="#fff" opacity=".5"><rect x="30" y="170" width="8" height="8"/><rect x="48" y="196" width="8" height="8"/><rect x="84" y="140" width="8" height="8"/><rect x="190" y="120" width="8" height="8"/><rect x="238" y="170" width="8" height="8"/><rect x="302" y="150" width="8" height="8"/></g><circle cx="320" cy="60" r="24" fill="#fff" opacity=".6"/>',
            table: '<circle cx="140" cy="150" r="82" fill="#fff" opacity=".55"/><circle cx="140" cy="150" r="58" fill="#000" opacity=".12"/><circle cx="118" cy="140" r="14" fill="#fff" opacity=".6"/><circle cx="160" cy="162" r="18" fill="#fff" opacity=".45"/><circle cx="290" cy="100" r="46" fill="#fff" opacity=".5"/><circle cx="290" cy="100" r="28" fill="#000" opacity=".13"/><circle cx="300" cy="230" r="38" fill="#fff" opacity=".4"/><rect x="236" y="196" width="10" height="80" rx="5" fill="#fff" opacity=".6" transform="rotate(20 241 236)"/>',
            cafe: '<ellipse cx="140" cy="200" rx="70" ry="14" fill="#000" opacity=".15"/><path d="M80 130h120v50a60 60 0 0 1-120 0z" fill="#fff" opacity=".75"/><path d="M200 146h22a18 18 0 0 1 0 36h-26" stroke="#fff" stroke-width="10" fill="none" opacity=".7"/><path d="M110 108c-10-18 10-24 0-42M150 108c-10-18 10-24 0-42M180 108c-10-18 10-24 0-42" stroke="#fff" stroke-width="5" fill="none" opacity=".6" stroke-linecap="round"/><circle cx="310" cy="210" r="46" fill="#fff" opacity=".35"/>',
            bowl: '<g fill="#fff" opacity=".8"><rect x="230" y="70" width="26" height="70" rx="13"/><rect x="270" y="90" width="26" height="70" rx="13"/><rect x="310" y="70" width="26" height="70" rx="13"/><rect x="250" y="120" width="26" height="70" rx="13"/><rect x="290" y="120" width="26" height="70" rx="13"/></g><circle cx="120" cy="190" r="56" fill="#000" opacity=".4"/><g fill="#fff" opacity=".6"><circle cx="106" cy="170" r="6"/><circle cx="126" cy="166" r="6"/><circle cx="116" cy="184" r="6"/></g><path d="M0 260h400" stroke="#fff" stroke-width="6" opacity=".4"/>',
            games: '<rect x="60" y="90" width="96" height="96" rx="20" fill="#fff" opacity=".85" transform="rotate(-12 108 138)"/><g fill="#000" opacity=".5" transform="rotate(-12 108 138)"><circle cx="86" cy="116" r="8"/><circle cx="130" cy="116" r="8"/><circle cx="108" cy="138" r="8"/><circle cx="86" cy="160" r="8"/><circle cx="130" cy="160" r="8"/></g><rect x="210" y="130" width="96" height="96" rx="20" fill="#fff" opacity=".7" transform="rotate(14 258 178)"/><g fill="#000" opacity=".45" transform="rotate(14 258 178)"><circle cx="236" cy="156" r="8"/><circle cx="280" cy="200" r="8"/></g><circle cx="320" cy="60" r="22" fill="#fff" opacity=".5"/>',
            water: '<circle cx="300" cy="70" r="32" fill="#fff" opacity=".7"/><path d="M-10 170c30-20 60-20 90 0s60 20 90 0 60-20 90 0 60 20 90 0 40-20 50-12v160H-10z" fill="#fff" opacity=".3"/><path d="M-10 220c30-20 60-20 90 0s60 20 90 0 60-20 90 0 60 20 90 0 40-20 50-12v100H-10z" fill="#000" opacity=".16"/><ellipse cx="150" cy="190" rx="44" ry="10" fill="#fff" opacity=".5"/>',
            museum: '<rect x="40" y="50" width="120" height="150" fill="#fff" opacity=".7" rx="4"/><rect x="52" y="62" width="96" height="126" fill="#000" opacity=".2"/><circle cx="100" cy="110" r="26" fill="#fff" opacity=".5"/><rect x="200" y="70" width="150" height="100" fill="#fff" opacity=".6" rx="4"/><rect x="212" y="82" width="126" height="76" fill="#000" opacity=".18"/><rect x="0" y="250" width="400" height="50" fill="#000" opacity=".2"/>',
            friends:
                '<g fill="#fff" opacity=".7"><circle cx="110" cy="120" r="30"/><circle cx="200" cy="100" r="34"/><circle cx="292" cy="124" r="30"/></g><g fill="#000" opacity=".22"><path d="M50 280c0-60 30-86 60-86s60 26 60 86zM140 280c0-66 30-94 60-94s60 28 60 94zM232 280c0-60 30-86 60-86s60 26 60 86z"/></g>',
            market: '<path d="M0 50h400" stroke="#fff" stroke-width="3" opacity=".6"/><g fill="#fff" opacity=".85"><ellipse cx="60" cy="100" rx="22" ry="28"/><ellipse cx="150" cy="120" rx="26" ry="32"/><ellipse cx="250" cy="96" rx="22" ry="28"/><ellipse cx="340" cy="124" rx="24" ry="30"/></g><g stroke="#fff" stroke-width="2" opacity=".6"><path d="M60 50v22M150 50v38M250 50v22M340 50v44"/></g><rect x="0" y="230" width="400" height="70" fill="#000" opacity=".22"/>',
            picnic: '<rect x="40" y="130" width="320" height="140" fill="#fff" opacity=".45" transform="skewX(-12)"/><g fill="#000" opacity=".12" transform="skewX(-12)"><rect x="40" y="130" width="40" height="140"/><rect x="120" y="130" width="40" height="140"/><rect x="200" y="130" width="40" height="140"/><rect x="280" y="130" width="40" height="140"/></g><circle cx="150" cy="190" r="26" fill="#fff" opacity=".8"/><circle cx="240" cy="210" r="20" fill="#fff" opacity=".7"/><circle cx="320" cy="70" r="28" fill="#fff" opacity=".55"/>',
            castle: '<g fill="#000" opacity=".28"><rect x="110" y="110" width="40" height="120"/><rect x="170" y="80" width="50" height="150"/><rect x="240" y="120" width="40" height="110"/><rect x="100" y="100" width="60" height="12"/><rect x="160" y="70" width="70" height="12"/><rect x="230" y="110" width="60" height="12"/></g><g fill="#000" opacity=".22"><path d="M0 300l40-100 40 100zM300 300l36-110 36 110z"/></g><circle cx="50" cy="60" r="26" fill="#fff" opacity=".6"/>'
        };

        unsplashUrl = (id, width) =>
            `https://images.unsplash.com/photo-${id}?auto=format&fit=crop&w=${width}&q=70`;

        person = (id) => people[id] || { id, name: id, c: 0 };

        renderAvatar = (member, className = '', extra = '') =>
            `<span class="av c${member.c} ${className}" title="${escapeHtml(member.name)}" ${extra}>${memberAvatarImage(member)}</span>`;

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
            const scrim =
                openModal(`<div class="row sp"><h3 id="meetingHeading">${meeting.on ? 'Edit meeting' : 'Schedule a meeting'}</h3><button class="chip" data-close aria-label="Close">${icon('x')}</button></div>
   <form id="meetingForm" class="mt24">
    <label class="field"><span>Date</span><input class="in" id="meetingDate" type="date" value="${escapeHtml(date)}" required></label>
    <label class="field"><span>Time</span><input class="in" id="meetingTime" type="time" value="${escapeHtml(meeting.time24 || '20:30')}" required></label>
    <label class="field"><span>Meeting link</span><input class="in" id="meetingURL" type="url" placeholder="https://meet.google.com/..." value="${escapeHtml(demo ? '' : meeting.link || '')}" required></label>
    <p class="sm mut">Paste a Google Meet, Zoom, Teams, or other HTTPS meeting link.</p><p id="meetingError" class="roomError" role="alert"></p>
    <button class="btn y blk mt24" type="submit">Save meeting ${icon('check')}</button>
   </form>`);
            scrim.querySelector('#meetingForm').addEventListener('submit', async (event) => {
                event.preventDefault();
                const error = scrim.querySelector('#meetingError');
                const input = scrim.querySelector('#meetingURL');
                let link;
                try {
                    link = new URL(input.value.trim());
                    if (link.protocol !== 'https:' || link.hostname === 'meet.gather.app')
                        throw Error();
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
                    await repository.post(currentRoom.id, 'meeting', { at: dateISO + 'T' + time24, link: link.href, version: currentRoom.version });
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

        actions.soon = handlePrototypeAction;


        renderPage();
    }

    content.addEventListener('click', (event) => {
        if (event.target.closest('[data-retry]')) return initializePage();
        const button = event.target.closest('[data-act]');
        if (button && !button.disabled) actions[button.dataset.act]?.(button);
    });
    initializePage();
})();
