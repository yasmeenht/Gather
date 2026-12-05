/* Dashboard room data is shared with the rooms page. */
(() => {
    'use strict';

    const repository = {
        endpoint: '/api/rooms',
        async load() {
            // X-Requested-With makes the server answer 401 instead of redirecting to the login HTML.
            const response = await fetch(this.endpoint, { headers: { Accept: 'application/json', 'X-Requested-With': 'XMLHttpRequest' } });
            if (response.status === 401) {
                location.assign('/pages/login/login.html?returnUrl=' + encodeURIComponent(location.pathname + location.search));
                return new Promise(() => {});
            }
            if (!response.ok) throw new Error(`Rooms request failed (${response.status})`);
            const data = await response.json();
            if (!Array.isArray(data.rooms) || !data.people || !data.types) throw new Error('Invalid rooms data');
            for (const room of data.rooms) {
                if (!room.id || !room.name || !Array.isArray(room.members) || !room.votes) throw new Error('Invalid room record');
            }
            return data;
        }
    };
    window.GatherDashboardRepository = repository;
    let data;
    // IntersectionObserver reveals cards when they enter the viewport, without a scroll handler.
    let observer;
    const yourTurn = document.querySelector('#dashboardYourTurn');
    const upcoming = document.querySelector('.dashboardUpcomingPlan');
    const upcomingTemplate = upcoming.innerHTML;
    const currentUserId = () => data.currentUserId || 'me';
    const text = (selector, value) => { const element = document.querySelector(selector); if (element) element.textContent = value; };
    const escapeHTML = value => String(value ?? '').replace(/[&<>"']/g, color => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[color]));
    const roomsURL = '../rooms/rooms.html';

    function getRoomStatus(room) {
        if (room.members.some(member => member.id === currentUserId() && !member.joined)) {
            const host = (room.members.find(member => member.host)?.name || '').split(' ')[0] || 'Someone';
            return { text: `${host} invited you · invitation pending`, action: 'View invitation', page: '../room/room.html', needsYou: true };
        }
        const total = room.members.length;
        const submitted = room.members.filter(member => member.prefs).length;
        const voted = Object.keys(room.votes).length;
        const me = room.members.find(member => member.id === currentUserId());
        if (room.stage === 'setup') return { text: `${room.members.filter(member => member.joined).length} of ${total} joined`, action: 'Invite members', page: '../invite/invite.html', needsYou: true };
        if (room.stage === 'prefs') {
            if (me && !me.prefs) return { text: `Waiting for your preferences · ${submitted}/${total}`, action: 'Add preferences', page: '../preferences/preferences.html', needsYou: true };
            return { text: `${submitted}/${total} submitted`, action: submitted === total ? 'Find the top 3' : 'Open room', page: submitted === total ? '../combine/combine.html' : '../room/room.html', needsYou: false };
        }
        if (room.stage === 'recs') return { text: 'Recommendations ready', action: 'See top 3', page: '../recommendations/recommendations.html', needsYou: true };
        if (room.stage === 'vote') {
            const mine = Object.hasOwn(room.votes, currentUserId());
            return { text: mine ? `${voted}/${total} voted` : `Your vote is needed · ${voted}/${total} voted`, action: mine ? 'See voting' : 'Vote now', page: '../vote/vote.html', needsYou: !mine };
        }
        if (room.stage === 'final') return { text: 'Final plan ready', action: 'View plan', page: '../final/final.html', needsYou: false };
        return { text: 'Completed', action: 'View memories', page: '../archive/archive.html', needsYou: false };
    }
    const roomLink = room => `${getRoomStatus(room).page}?room=${encodeURIComponent(room.id)}`;
    const colors = ['#FFE17A', '#8CE7C0', '#C9C2FF', '#FFB8A6', '#A9D4FF', '#F7C6E8'];
    function avatars(members) {
        const stack = document.createDocumentFragment();
        for (const member of members.slice(0, 6)) {
            const person = { ...data.people[member.id], ...member };
            const avatar = document.createElement('span');
            avatar.className = 'dashboardMemberAvatar';
            avatar.style.background = colors[person.c] || colors[0];
            avatar.title = person.name || person.id;
            avatar.textContent = (person.name || person.id || '?').split(' ').map(word => word[0]).join('').slice(0, 2).toUpperCase();
            stack.append(avatar);
        }
        if (members.length > 6) {
            const more = document.createElement('span'); more.className = 'dashboardMemberAvatar'; more.textContent = `+${members.length - 6}`; stack.append(more);
        }
        return stack;
    }
    const icons = {
        restaurant: '<path d="M7 3v8M4.5 3v5a2.5 2.5 0 0 0 5 0V3M7 11v10M17 21V3c-2.5 1-4 4-4 8h4"/>',
        activity: '<circle cx="14.5" cy="5" r="2"/><path d="M7 21l3.5-7 3 2.5L15 21M8 11l3-3 3.5 1.5 2.5 4M10.5 14l-1-3.5"/>',
        tourism: '<path d="M3 10l9-6 9 6M5 10v9M9.5 10v9M14.5 10v9M19 10v9M3 20h18"/>',
        other: '<path d="M12 3l2.1 5.9L20 11l-5.9 2.1L12 19l-2.1-5.9L4 11l5.9-2.1z"/>'
    };
    function roomCard(room, index) {
        const status = getRoomStatus(room);
        const card = document.createElement('a');
        card.className = 'turn ' + ['a','b','c','d'][index % 4] + ' rv dashboardRoomCard dashboardReveal'; card.href = roomLink(room);
        card.style.setProperty('--animationIndex', index);
        card.style.setProperty('--i', index);
        card.style.setProperty('--hr', `${[-1.2, 1, -.8, 1.2][index % 4]}deg`);
        const hostedByYou = room.members.find(member => member.host)?.id === currentUserId();
        card.innerHTML = `
            <svg aria-hidden="true" class="ic big-ic" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.2" stroke-linecap="round" stroke-linejoin="round">${icons[room.type] || icons.other}</svg>
            <div><span class="chip sm ink dashboardRoomStatus"><span class="dashboardStatusDot"></span>${escapeHTML(status.text)}</span>
            <h3 class="dashboardRoomTitle">${escapeHTML(room.name)}</h3>
            <p class="dashboardRoomDescription">${escapeHTML(data.types[room.type]?.short || room.type)} · ${escapeHTML(room.area)} · ${room.members.length} members${hostedByYou ? ' · Hosted by you' : ''}</p></div>
            <div class="dashboardRoomBottom"><div class="dashboardAvatarStack"></div><span class="btn s k dashboardRoomAction">${escapeHTML(status.action)} →</span></div>`;
        card.querySelector('.dashboardAvatarStack').append(avatars(room.members));
        return card;
    }
    // A new account: one sentence and the way to start, in place of the room cards.
    function renderEmptyState() {
        text('.dashboardWelcomeDescription', 'Your first plan starts with one room.');
        document.querySelector('.dashboardWaitingBadge').style.display = 'none';
        yourTurn.innerHTML = gatherEmptyState({
            note: 'your first plan starts here',
            title: 'No Gathers yet',
            text: 'Pick what you’re planning, invite your people, and Gather turns everyone’s answers into one plan.',
            action: { label: 'Start a Gather →', href: '/pages/create/create.html' }
        });
        document.querySelector('#dashboardInProgressSection').hidden = true;
    }
    function renderRooms() {
        if (!data.rooms.length) return renderEmptyState();
        const needsYou = data.rooms.filter(room => getRoomStatus(room).needsYou);
        text('.dashboardWelcomeDescription', `${needsYou.length} room${needsYou.length === 1 ? ' needs' : 's need'} something from you.`);
        text('.dashboardWaitingBadge', `${needsYou.length} waiting`);
        yourTurn.replaceChildren(...needsYou.map(roomCard));
        document.querySelector('.dashboardWaitingBadge').style.display = '';
        if (!needsYou.length) yourTurn.textContent = 'All caught up.';
        const rest = data.rooms.filter(room => !needsYou.includes(room));
        const section = document.querySelector('#dashboardInProgressSection');
        section.hidden = !rest.length;
        document.querySelector('#dashboardInProgress').replaceChildren(...rest.map((room, index) => roomCard(room, index + 2)));
    }
    function renderUpcomingPlan() {
        upcoming.innerHTML = upcomingTemplate;
        const room = data.rooms.find(room => room.stage === 'final');
        upcoming.classList.remove('rv', 'z', 'vis', 'dashboardReveal', 'dashboardRevealZoom');
        upcoming.classList.toggle('ticketcard', !!room);
        if (!room) {
            upcoming.innerHTML = gatherEmptyState({ compact: true, icon: 'calendar', tone: 'mint',
                title: 'Nothing locked in yet', text: 'When a room picks its final plan, it shows up here.' });
            return;
        }
        const plan = room.finalPlan || {};
        text('#upcomingDate', room.date || 'Date to be confirmed');
        text('#upcomingTitle', plan.name || room.destination || room.name);
        text('#upcomingLocation', `${plan.category || room.destinationCategory || data.types[room.type]?.short || room.type} · ${plan.area || room.destinationArea || room.area || room.city}`);
        text('#upcomingMembersText', `${room.members.length} going · ${room.time || 'Time to be confirmed'}`);
        document.querySelector('#upcomingAvatars').append(avatars(room.members));
        document.querySelector('#dashboardOpenPlan').href = roomLink(room);
        const image = document.querySelector('#upcomingPlanImage');
        image.src = plan.image || room.destinationImage || '../../assets/img/sunset.jpg';
        image.alt = plan.name || room.destination || room.name;
        image.onerror = () => { image.onerror = null; image.src = '../../assets/img/sunset.jpg'; };
        // The shared JSON may provide a relative-day caption. Avoid stale hardcoded dates.
        const sticker = upcoming.querySelector('.dashboardUpcomingSticker');
        sticker.hidden = !plan.caption;
        if (plan.caption) sticker.textContent = plan.caption;
        upcoming.classList.add('rv', 'z', 'dashboardReveal', 'dashboardRevealZoom');
    }

    // Only the user's own completed rooms; there are no sample Gathers any more.
    const archiveImages = {bowl1:'1545056453-f0359c3df6db',castle:'1689423685716-89f5e25eaed6',mezze:'1542528180-0c79567c66de',desert1:'1558985040-ed4d5029dd50',ruins2:'1680423139832-49a9b706fb00'};
    function completedArchiveItems() {
        return (data?.rooms || []).filter(room => room.stage === 'done').map(room => {
            const date = new Intl.DateTimeFormat('en-GB', { day: 'numeric', month: 'short', year: 'numeric' }).format(new Date(room.completedAt || Date.now()));
            return {
                id: room.archive?.id || 'a-' + room.id,
                name: room.name,
                date,
                imageKey: room.recommendations?.[room.winner ?? 0]?.ph || data.types[room.type]?.ph,
                image: room.finalPlan?.image,
                photos: room.archive?.photos?.length || 0
            };
        });
    }

    function renderArchive() {
        const monthNames = ['Jan','Feb','Mar','Apr','May','Jun','Jul','Aug','Sep','Oct','Nov','Dec'];
        const dateOf = item => { const [day,month,year] = item.date.split(' '); return new Date(+year, monthNames.indexOf(month), +day); };
        const recent = completedArchiveItems();
        recent.sort((firstItem,secondItem) => dateOf(secondItem) - dateOf(firstItem));
        const gallery = document.querySelector('#dashboardRecentArchive');
        if (!recent.length) {
            if (!data) { gallery.textContent = 'Loading…'; return; }
            gallery.innerHTML = gatherEmptyState({ compact: true, icon: 'camera', tone: 'but',
                title: 'No memories yet', text: 'Finished Gathers and their photos land here.' });
            return;
        }
        gallery.replaceChildren(...recent.map((item,index) => {
            const card = document.createElement('a'); card.className = 'pol-card rv dashboardArchiveCard dashboardReveal';
            card.href = `../gallery/gallery.html?archive=${encodeURIComponent(item.id)}`;
            card.style.setProperty('--r', [-3,2,-1.5,3,-2][index % 5] + 'deg');
            card.style.setProperty('--animationIndex', index);
            card.innerHTML = `<img src="${item.image || (archiveImages[item.imageKey] ? "https://images.unsplash.com/photo-" + archiveImages[item.imageKey] + "?w=500" : "../../assets/img/sunset.jpg")}" alt="${escapeHTML(item.name)}"><h3>${escapeHTML(item.name)}</h3><p>${item.date} · ${item.photos} photos</p>`;
            card.querySelector('img').onerror = function () { this.onerror = null; this.src = '../../assets/img/sunset.jpg'; };
            return card;
        }));
    }
    function initializeAnimations() {
        observer?.disconnect();
        const elements = document.querySelectorAll('.dashboardReveal');
        if (matchMedia('(prefers-reduced-motion: reduce)').matches || !('IntersectionObserver' in window)) { elements.forEach(element => element.classList.add('visible', 'vis')); return; }
        observer = new IntersectionObserver(entries => entries.forEach(entry => { if (entry.isIntersecting) { entry.target.classList.add('visible', 'vis'); observer.unobserve(entry.target); } }), {threshold:.1});
        elements.forEach(element => observer.observe(element));
    }
    async function loadRooms() {
        yourTurn.textContent = 'Loading your rooms…';
        text('.dashboardWelcomeDescription', 'Loading your rooms…');
        text('.dashboardWaitingBadge', 'Loading…');
        upcoming.textContent = 'Loading upcoming plans…';
        document.querySelector('#dashboardInProgressSection').hidden = true;
        try {
            data = await repository.load();
            renderRooms(); renderUpcomingPlan(); renderArchive(); initializeAnimations();
            const user = window.gatherCurrentUser;
            if (user?.firstName) text('.dashboardGreeting', 'Good evening, ' + user.firstName + '.');
            if (user?.initials) text('#dashboardProfileAvatar', user.initials);
        } catch (error) {
            console.error('Dashboard rooms loading failed:', error);
            text('.dashboardWelcomeDescription', 'Your rooms couldn’t be loaded.');
            text('.dashboardWaitingBadge', 'Unavailable');
            yourTurn.innerHTML = '<div role="alert"><p>We couldn’t load your rooms.</p><button type="button" class="dashboardOpenPlanButton" data-retry-rooms>Try again</button></div>';
            upcoming.textContent = 'Upcoming plans are unavailable.';
        }
    }
    yourTurn.addEventListener('click', event => { if (event.target.closest('[data-retry-rooms]')) loadRooms(); });
    document.querySelectorAll('a[href="../rooms/rooms.html"]').forEach(link => { link.href = roomsURL; });
    document.querySelector('.bell').addEventListener('click', function () {
        const existing = document.querySelector('.dashboardNotificationsPanel');
        if (existing) { existing.remove(); return; }
        const panel = document.createElement('section');
        panel.className = 'dashboardNotificationsPanel';
        panel.setAttribute('aria-label', 'Notifications');
        panel.innerHTML = '<div class="row sp"><h3>Notifications</h3><button class="chip" type="button" aria-label="Close notifications">×</button></div>';
        panel.querySelector('button').addEventListener('click', function () { panel.remove(); });
        const pendingRooms = (data?.rooms || []).filter(room => getRoomStatus(room).needsYou);
        for (const room of pendingRooms) {
            const notice = document.createElement('p');
            const link = document.createElement('a');
            link.href = roomLink(room);
            link.textContent = room.name + ' · ' + getRoomStatus(room).action;
            notice.append(link); panel.append(notice);
        }
        if (!pendingRooms.length) { const notice = document.createElement('p'); notice.textContent = 'All caught up.'; panel.append(notice); }
        document.body.append(panel);
    });
    renderArchive(); initializeAnimations(); loadRooms();
})();
