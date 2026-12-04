/* User lookup, room persistence, and page rendering are kept separate. */
(() => {
    'use strict';

    const scriptURL = document.currentScript.src;
    const roomId = new URLSearchParams(location.search).get('room');
    const store = window.GatherRoomStore;
    const repository = {
        async loadJSON(relativePath) {
            const response = await fetch(new URL(relativePath, scriptURL), {
                headers: { Accept: 'application/json' }
            });

            if (!response.ok) throw new Error(`Request failed (${response.status})`);
            return response.json();
        },

        // Rooms come from the server; users.json stays until step 6.
        async loadRooms() {
            // X-Requested-With makes the server answer 401 instead of redirecting to the login HTML.
            const response = await fetch('/api/rooms', {
                headers: { Accept: 'application/json', 'X-Requested-With': 'XMLHttpRequest' }
            });
            if (response.status === 401) {
                location.assign('/pages/login/login.html?returnUrl=' + encodeURIComponent(location.pathname + location.search));
                return new Promise(() => {});
            }
            if (!response.ok) throw new Error(`Request failed (${response.status})`);
            return response.json();
        },

        async load() {
            const [roomsData, usersData] = await Promise.all([
                this.loadRooms(),
                this.loadJSON('../../users.json')
            ]);

            if (!Array.isArray(roomsData.rooms) || !Array.isArray(usersData.users)) {
                throw new Error('Invalid rooms or users data');
            }

            const ids = new Set();

            for (const user of usersData.users) {
                if (!user.id || !user.name || ids.has(user.id)) {
                    throw new Error('Each user must have a unique ID and a name');
                }

                ids.add(user.id);
            }

            return { roomsData, usersData };
        },

        async saveRoom(updatedRoom) {
            return store.update(updatedRoom);
        }
    };

    window.GatherInviteRepository = repository;

    const colors = ['#FFE17A', '#8CE7C0', '#C9C2FF', '#FFB8A6', '#A9D4FF', '#F7C6E8'];
    const query = document.querySelector('#inviteSearch');
    const form = document.querySelector('#inviteForm');
    const contacts = document.querySelector('#inviteContacts');
    const members = document.querySelector('#inviteMembers');
    const page = document.querySelector('#invitePage');
    const loadState = document.querySelector('#inviteLoadState');
    let room;
    let users = [];
    let currentUserId;
    let busy = false;
    let actualInviteURL;
    const icons = {
        check: '<svg class="ic " viewBox="0 0 24 24" aria-hidden="true"><path d="M5 12.5l4.5 4.5L19 7.5"/></svg>',
        copy: '<svg class="ic " viewBox="0 0 24 24" aria-hidden="true"><rect x="8.5" y="8.5" width="12" height="12" rx="3"/><path d="M15.5 8.5V6a2 2 0 0 0-2-2H6a2 2 0 0 0-2 2v7.5a2 2 0 0 0 2 2h2.5"/></svg>',
        plus: '<svg class="ic " viewBox="0 0 24 24" aria-hidden="true"><path d="M12 5v14M5 12h14"/></svg>'
    };

    function element(tag, className, text) {
        const node = document.createElement(tag);
        if (className) node.className = className;
        if (text !== undefined) node.textContent = text;
        return node;
    }

    function avatar(person) {
        const node = element(
            'span',
            'av',
            person.name
                .split(' ')
                .map((word) => word[0])
                .join('')
                .slice(0, 2)
                .toUpperCase()
        );
        node.style.background = colors[person.c] || colors[0];
        node.title = person.name;
        return node;
    }

    function announce(message, failed = false) {
        const node = document.querySelector('#inviteMessage');
        node.textContent = message;
        node.classList.toggle('error', failed);
    }

    function isManager() {
        return room.members.some((member) => member.id === currentUserId && member.host);
    }

    function displayPerson(member) {
        return { ...member, ...users.find((user) => user.id === member.id) };
    }

    function renderContacts() {
        const search = query.value.trim().toLowerCase();
        const matching = users.filter((user) => {
            return (
                user.id !== currentUserId &&
                user.contact !== false &&
                user.status !== 'inactive' &&
                (!search ||
                    user.name.toLowerCase().includes(search) ||
                    user.email?.toLowerCase().includes(search))
            );
        });

        contacts.replaceChildren();

        for (const user of matching) {
            const member = room.members.find((member) => member.id === user.id);
            const pendingEmail = room.invitations?.some(
                (invitation) => invitation.email.toLowerCase() === user.email?.toLowerCase()
            );
            const row = element('div', `contact ${member || pendingEmail ? 'sent' : ''}`);
            const identity = element('div', 'contactIdentity');
            identity.append(element('b', '', user.name));

            const button = element(
                'button',
                `btn s ${member || pendingEmail ? 'm' : 'k'}`,
                member?.joined ? 'In room' : member || pendingEmail ? 'Sent' : 'Invite'
            );
            if (member || pendingEmail) button.insertAdjacentHTML('afterbegin', icons.check);
            button.type = 'button';
            button.disabled = Boolean(member || pendingEmail || !isManager() || busy);
            button.dataset.user = user.id;
            button.setAttribute('aria-label', `${button.textContent} ${user.name}`);
            row.append(avatar(user), identity, button);
            contacts.append(row);
        }

        if (!matching.length)
            contacts.append(
                element(
                    'p',
                    'mut',
                    'No matching contacts. Enter an email to add a pending invitation.'
                )
            );
    }

    function renderMembers() {
        members.replaceChildren();
        const joined = room.members.filter((member) => member.joined).length;
        const pending = room.members.length - joined + (room.invitations?.length || 0);
        document.querySelector('#inviteMemberCount').textContent =
            `${joined} joined · ${pending} pending`;

        for (const member of room.members) {
            const person = displayPerson(member);
            const row = element('div', 'mem');
            const identity = element('div', 'memberIdentity');
            identity.append(element('b', '', person.name));
            if (member.host) identity.append(element('span', 'chip sm but', 'Room manager'));
            if (member.id === currentUserId) identity.append(element('span', 'sm mut', '(you)'));
            row.append(
                avatar(person),
                identity,
                element(
                    'span',
                    `chip sm ${member.joined ? 'mint' : 'line'}`,
                    member.joined ? 'Joined' : 'Pending'
                )
            );
            members.append(row);
        }

        for (const invitation of room.invitations || []) {
            const row = element('div', 'mem');
            row.append(
                element('span', 'av c2', '@'),
                element('b', 'memberIdentity', invitation.email),
                element('span', 'chip sm line', 'Pending')
            );
            members.append(row);
        }
    }

    async function inviteUser(user) {
        if (room.members.some((member) => member.id === user.id)) {
            announce(`${user.name} is already in this room or invited.`);
            return;
        }

        const next = structuredClone(room);
        next.members.push({
            id: user.id,
            name: user.name,
            c: user.c || 0,
            host: false,
            joined: false,
            prefs: false,
            voted: false
        });
        next.invitations = (next.invitations || []).filter(
            (invitation) => invitation.email.toLowerCase() !== user.email?.toLowerCase()
        );
        await repository.saveRoom(next);
        room = next;
        announce(`${user.name} added as a pending invitation.`);
    }

    async function addEmail(email) {
        const normalized = email.toLowerCase();

        if (room.invitations?.some((invitation) => invitation.email.toLowerCase() === normalized)) {
            announce('That email already has a pending invitation.');
            return;
        }

        const next = structuredClone(room);
        next.invitations = [
            ...(next.invitations || []),
            {
                id: crypto.randomUUID(),
                email: normalized,
                status: 'pending',
                createdAt: new Date().toISOString()
            }
        ];
        await repository.saveRoom(next);
        room = next;
        announce('Email added as a pending invitation. No email is sent in this prototype.');
    }

    async function runInvitation(action) {
        if (busy || !isManager()) return;
        busy = true;
        document.querySelector('#inviteAdd').disabled = true;

        try {
            await action();
            renderContacts();
            renderMembers();
        } catch (error) {
            console.error(error);
            announce(
                'The invitation preview could not update. Please try again.',
                true
            );
        } finally {
            busy = false;
            document.querySelector('#inviteAdd').disabled = !isManager();
            renderContacts();
        }
    }

    form.addEventListener('submit', (event) => {
        event.preventDefault();
        const value = query.value.trim();
        const exact = users.filter(
            (user) =>
                user.status !== 'inactive' &&
                (user.name.toLowerCase() === value.toLowerCase() ||
                    user.email?.toLowerCase() === value.toLowerCase())
        );

        if (!value) return announce('Enter a name or email first.', true);
        if (exact.length > 1)
            return announce(
                'More than one user has that name. Choose a contact below or enter their email.',
                true
            );
        if (exact.length === 1) return runInvitation(() => inviteUser(exact[0]));
        if (/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(value)) return runInvitation(() => addEmail(value));
        announce('Choose a matching contact below, or enter a valid email address.', true);
    });

    contacts.addEventListener('click', (event) => {
        const button = event.target.closest('[data-user]');
        if (!button) return;
        const user = users.find((user) => user.id === button.dataset.user);
        if (user) runInvitation(() => inviteUser(user));
    });

    query.addEventListener('input', () => {
        announce('');
        renderContacts();
    });

    document.querySelector('#inviteCopy').addEventListener('click', async () => {
        const input = document.querySelector('#inviteLink');

        try {
            await navigator.clipboard.writeText(actualInviteURL);
            announce('Invite link copied.');
        } catch {
            input.value = actualInviteURL;
            input.focus();
            input.select();
            announce('The link is selected. Press Ctrl+C to copy it.');
        }
    });

    async function loadNavbar() {
        const navbar = document.createElement('div');
        navbar.className = 'nav';
        navbar.innerHTML =
            '<div class="bar"><a class="brand" href="../home/home.html"><span class="mark"><i></i><i></i><i></i></span>Gather</a><div class="nav-links"><a href="../dashboard/dashboard.html">Dashboard</a><a class="on" aria-current="page" href="../rooms/rooms.html">Rooms</a><a href="../archive/archive.html">Archive</a><a href="../profile/profile.html">Profile</a></div><span style="width:8px"></span><button class="bell" type="button" aria-label="Notifications"><svg class="ic " viewBox="0 0 24 24" aria-hidden="true"><path d="M6 16.5V11a6 6 0 1 1 12 0v5.5l1.5 2h-15z"/><path d="M10 21h4"/></svg><s></s></button><a class="btn s" href="../create/create.html"><svg class="ic " viewBox="0 0 24 24" aria-hidden="true"><path d="M12 5v14M5 12h14"/></svg>New Gather</a><a href="../profile/profile.html" style="padding:0"><span class="av c0">' + (window.gatherCurrentUser?.initials || 'LH') + '</span></a></div>';
        document.querySelector('#dashboardNavbar').replaceChildren(navbar);
    }

    async function start() {
        page.hidden = true;
        loadState.hidden = false;
        loadState.textContent = 'Loading your group…';

        try {
            const { roomsData, usersData } = await repository.load();
            await loadNavbar();

            room = roomId ? roomsData.rooms.find((room) => room.id === roomId) : roomsData.rooms[0];
            if (!room) {
                loadState.textContent = 'This Gather could not be found in this browser.';
                return;
            }
            // A real room loaded, so the create form's draft is no longer needed.
            window.GatherPreviewState?.removeItem('gather.create.draft.v1');
            users = usersData.users;
            currentUserId = usersData.currentUserId || roomsData.currentUserId || 'me';
            const link = new URL('../room/room.html', location.href);
            link.searchParams.set('room', room.id);
            link.searchParams.set('view', 'invitation');
            actualInviteURL = link.href;
            document.querySelector('#inviteLink').value =
                actualInviteURL;
            document.querySelector('#inviteRoomName').textContent = room.name;
            const roomURL = `../room/room.html?room=${encodeURIComponent(room.id)}${room.id === 'demo-created' ? '&view=ready' : ''}`;
            document.querySelector('#inviteSkip').href = roomURL;
            document.querySelector('#inviteContinue').href = roomURL;
            document.querySelector('#inviteAdd').disabled = !isManager();
            query.disabled = !isManager();
            if (!isManager()) announce('Only the room manager can add invitations.');
            renderContacts();
            renderMembers();
            loadState.hidden = true;
            page.hidden = false;
            const reduced = matchMedia('(prefers-reduced-motion: reduce)').matches;
            page.querySelectorAll('.rv').forEach((node) => {
                if (reduced) node.classList.add('vis');
                else requestAnimationFrame(() => node.classList.add('vis'));
            });
        } catch (error) {
            console.error(error);
            loadState.replaceChildren(
                element('p', '', 'We couldn’t load your group. Please try again.')
            );
            const retry = element('button', 'btn mt16', 'Try again');
            retry.type = 'button';
            retry.addEventListener('click', start);
            loadState.append(retry);
        }
    }

    start();
})();
