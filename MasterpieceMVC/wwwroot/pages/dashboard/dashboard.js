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
    // Photos per finished room. null means the count is unknown, so the card shows only the date.
    let photoCounts = null;
    async function loadPhotoCounts() {
        const response = await fetch('/api/albums', { headers: { Accept: 'application/json', 'X-Requested-With': 'XMLHttpRequest' } });
        if (!response.ok) throw new Error(`Albums request failed (${response.status})`);
        return new Map((await response.json()).map(album => [String(album.roomId), album.photos.length]));
    }
    // IntersectionObserver reveals cards when they enter the viewport, without a scroll handler.
    let observer;
    const yourTurn = document.querySelector('#dashboardYourTurn');
    const upcoming = document.querySelector('.dashboardUpcomingPlan');
    const upcomingTemplate = upcoming.innerHTML;
    const currentUserId = () => data.currentUserId || 'me';
    const text = (selector, value) => { const element = document.querySelector(selector); if (element) element.textContent = value; };
    const escapeHTML = value => String(value ?? '').replace(/[&<>"']/g, color => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[color]));
    const roomsURL = '../rooms/rooms.html';

    const roomActions = window.GatherRoomActions;
    const roomLink = room => roomActions.destination(roomActions.status(room).to);
    const isMine = room => room.members.some(member => member.id === currentUserId() && member.joined);

    // Each room goes into exactly one section, in this order of priority.
    function groupRooms() {
        const yourTurnRooms = data.rooms.filter(room => roomActions.needsYou(room));
        // The soonest locked plan comes first; plans without a date go last.
        const upcomingRoom = data.rooms
            .filter(room => room.stage === 'final' && !yourTurnRooms.includes(room))
            .sort((first, second) => (first.plannedDate || '9999').localeCompare(second.plannedDate || '9999'))[0];
        const completedRooms = data.rooms.filter(room => room.stage === 'done' && isMine(room));
        const inProgressRooms = data.rooms.filter(room =>
            !yourTurnRooms.includes(room) && room !== upcomingRoom && !completedRooms.includes(room));
        return { yourTurnRooms, upcomingRoom, completedRooms, inProgressRooms };
    }
    const showSection = (id, visible) => { document.querySelector(id).hidden = !visible; };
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
        const status = roomActions.status(room);
        const card = document.createElement('a');
        card.className = 'turn ' + ['a','b','c','d'][index % 4] + ' rv dashboardRoomCard dashboardReveal'; card.href = roomLink(room);
        card.style.setProperty('--animationIndex', index);
        card.style.setProperty('--i', index);
        card.style.setProperty('--hr', `${[-1.2, 1, -.8, 1.2][index % 4]}deg`);
        const hostedByYou = room.members.find(member => member.host)?.id === currentUserId();
        // Only people who joined count; a pending invitee (often the viewer) is not a member yet.
        const joinedMembers = room.members.filter(member => member.joined);
        card.innerHTML = `
            <svg aria-hidden="true" class="ic big-ic" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.2" stroke-linecap="round" stroke-linejoin="round">${icons[room.type] || icons.other}</svg>
            <div><span class="chip sm ink dashboardRoomStatus"><span class="dashboardStatusDot"></span>${escapeHTML(status.text)}</span>
            <h3 class="dashboardRoomTitle">${escapeHTML(room.name)}</h3>
            <p class="dashboardRoomDescription">${[data.types[room.type]?.short || room.type, room.area].filter(Boolean).map(escapeHTML).join(' · ')} · ${joinedMembers.length} ${joinedMembers.length === 1 ? 'member' : 'members'}${hostedByYou ? ' · Hosted by you' : ''}</p></div>
            <div class="dashboardRoomBottom"><div class="dashboardAvatarStack"></div><span class="btn s k dashboardRoomAction">${escapeHTML(status.cta)} →</span></div>`;
        card.querySelector('.dashboardAvatarStack').append(avatars(joinedMembers));
        return card;
    }
    // A new account: one sentence and the way to start, in place of the room cards.
    function renderEmptyState() {
        text('.dashboardWelcomeDescription', 'Your first plan starts with one room.');
        document.querySelector('.dashboardWaitingBadge').style.display = 'none';
        // One "start" button on an empty dashboard: the card's own (the navbar keeps its small one).
        const welcomeActions = document.querySelector('.dashboardWelcomeActions');
        if (welcomeActions) welcomeActions.hidden = true;
        yourTurn.innerHTML = gatherEmptyState({
            note: 'your first plan starts here',
            title: 'No Gathers yet',
            text: 'Pick what you’re planning, invite your people, and Gather turns everyone’s answers into one plan.',
            action: { label: 'Start a Gather →', href: '/pages/create/create.html' }
        });
        showSection('#dashboardYourTurnSection', true);
        showSection('#dashboardComingUpSection', false);
        showSection('#dashboardRecentSection', false);
        showSection('#dashboardInProgressSection', false);
    }
    function renderRooms() {
        if (!data.rooms.length) return renderEmptyState();
        const welcomeActions = document.querySelector('.dashboardWelcomeActions');
        if (welcomeActions) welcomeActions.hidden = false;
        const { yourTurnRooms, inProgressRooms } = groupRooms();
        const count = yourTurnRooms.length;
        text('.dashboardWelcomeDescription', count
            ? `${count} room${count === 1 ? ' needs' : 's need'} something from you.`
            : 'You’re all caught up.');
        text('.dashboardWaitingBadge', `${count} waiting`);
        document.querySelector('.dashboardWaitingBadge').style.display = '';
        yourTurn.replaceChildren(...yourTurnRooms.map(roomCard));
        // C12: the most urgent room (first in priority order) becomes one large "do this now" card.
        const hero = yourTurn.querySelector('.dashboardRoomCard');
        if (hero) {
            hero.classList.add('dashboardHeroCard');
            const note = document.createElement('span');
            note.className = 'dashboardHeroNote';
            note.textContent = 'do this now';
            hero.querySelector('.dashboardRoomStatus')?.before(note);
        }
        showSection('#dashboardYourTurnSection', count > 0);
        showSection('#dashboardInProgressSection', inProgressRooms.length > 0);
        document.querySelector('#dashboardInProgress').replaceChildren(...inProgressRooms.map((room, index) => roomCard(room, index + 2)));
    }
    function renderUpcomingPlan() {
        upcoming.innerHTML = upcomingTemplate;
        const room = data.rooms.length ? groupRooms().upcomingRoom : null;
        upcoming.classList.remove('rv', 'z', 'vis', 'dashboardReveal', 'dashboardRevealZoom');
        showSection('#dashboardComingUpSection', !!room);
        if (!room) return;
        const plan = room.finalPlan || {};
        text('#upcomingDate', room.date || 'Date to be confirmed');
        text('#upcomingTitle', plan.name || room.destination || room.name);
        const category = plan.category || room.destinationCategory || data.types[room.type]?.short || room.type;
        const area = plan.area || room.destinationArea || room.area || room.city;
        text('#upcomingLocation', [category, area].filter(Boolean).join(' · '));
        const going = room.members.filter(member => member.joined);
        text('#upcomingMembersText', `${going.length} going · ${room.time || 'Time to be confirmed'}`);
        document.querySelector('#upcomingAvatars').append(avatars(going));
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
        if (!data) return [];
        return groupRooms().completedRooms.map(room => {
            const date = new Intl.DateTimeFormat('en-GB', { day: 'numeric', month: 'short', year: 'numeric' }).format(new Date(room.completedAt || Date.now()));
            return {
                id: room.archive?.id || 'a-' + room.id,
                name: room.name,
                date,
                imageKey: room.recommendations?.[room.winner ?? 0]?.ph || data.types[room.type]?.ph,
                image: room.finalPlan?.image,
                photos: photoCounts ? photoCounts.get(String(room.id)) || 0 : null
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
            gallery.textContent = 'Loading…';
            showSection('#dashboardRecentSection', !data);
            return;
        }
        showSection('#dashboardRecentSection', true);
        gallery.replaceChildren(...recent.map((item,index) => {
            const card = document.createElement('a'); card.className = 'pol-card rv dashboardArchiveCard dashboardReveal';
            card.href = `../gallery/gallery.html?archive=${encodeURIComponent(item.id)}`;
            card.style.setProperty('--r', [-3,2,-1.5,3,-2][index % 5] + 'deg');
            card.style.setProperty('--animationIndex', index);
            card.innerHTML = `<img src="${item.image || (archiveImages[item.imageKey] ? "https://images.unsplash.com/photo-" + archiveImages[item.imageKey] + "?w=500" : "../../assets/img/sunset.jpg")}" alt="${escapeHTML(item.name)}"><h3>${escapeHTML(item.name)}</h3><p>${item.date}${item.photos === null ? '' : ` · ${item.photos} photo${item.photos === 1 ? '' : 's'}`}</p>`;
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
    // Copy pass: the greeting and the handwritten day follow the clock instead of always saying "Thursday evening".
    const partOfDay = () => { const hour = new Date().getHours(); return hour < 12 ? 'morning' : hour < 18 ? 'afternoon' : 'evening'; };
    const greeting = () => 'Good ' + partOfDay();
    text('.dashboardHandwriting', new Date().toLocaleDateString('en-US', { weekday: 'long' }) + ' ' + partOfDay());
    const greetingElement = document.querySelector('.dashboardGreeting');
    if (greetingElement) greetingElement.textContent = greetingElement.textContent.replace(/^Good evening/, greeting());

    async function loadRooms() {
        yourTurn.innerHTML = window.gatherEmptyState
            ? gatherEmptyState({ compact: true, icon: 'clock', tone: 'but', title: 'Loading your rooms…' })
            : 'Loading your rooms…';
        text('.dashboardWelcomeDescription', 'Loading your rooms…');
        text('.dashboardWaitingBadge', 'Loading…');
        upcoming.textContent = 'Loading upcoming plans…';
        showSection('#dashboardYourTurnSection', true);
        showSection('#dashboardInProgressSection', false);
        try {
            data = await repository.load();
            renderRooms(); renderUpcomingPlan(); renderArchive(); initializeAnimations();
            if (groupRooms().completedRooms.length)
                loadPhotoCounts().then(counts => { photoCounts = counts; renderArchive(); initializeAnimations(); })
                    .catch(error => console.error('Photo counts could not be loaded:', error));
            const user = window.gatherCurrentUser;
            if (user?.firstName) text('.dashboardGreeting', greeting() + ', ' + user.firstName + '.');
            if (user?.initials) text('#dashboardProfileAvatar', user.initials);
        } catch (error) {
            console.error('Dashboard rooms loading failed:', error);
            text('.dashboardWelcomeDescription', 'Your rooms couldn’t be loaded.');
            text('.dashboardWaitingBadge', 'Unavailable');
            yourTurn.innerHTML = window.gatherEmptyState
                ? gatherEmptyState({ compact: true, role: 'alert', icon: 'alert', tone: 'coral', title: 'We couldn’t load your rooms', text: 'Check your connection, then try again.', action: { label: 'Try again', data: { 'retry-rooms': '' } } })
                : '<div role="alert"><p>We couldn’t load your rooms.</p><button type="button" class="dashboardOpenPlanButton" data-retry-rooms>Try again</button></div>';
            upcoming.textContent = 'Upcoming plans are unavailable.';
            text('#dashboardRecentArchive', 'Completed plans are unavailable.');
        }
    }
    yourTurn.addEventListener('click', event => { if (event.target.closest('[data-retry-rooms]')) loadRooms(); });
    document.querySelectorAll('a[href="../rooms/rooms.html"]').forEach(link => { link.href = roomsURL; });
    renderArchive(); initializeAnimations(); loadRooms();
})();
