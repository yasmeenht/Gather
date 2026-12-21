/* Server data (rooms, contacts, invitations) and page rendering are kept separate. */
(() => {
    'use strict';

    const scriptURL = document.currentScript.src;
    const roomId = new URLSearchParams(location.search).get('room');
    const repository = {
        // X-Requested-With makes the server answer 401 instead of redirecting to the login HTML.
        async getJSON(url) {
            const response = await fetch(url, {
                headers: { Accept: 'application/json', 'X-Requested-With': 'XMLHttpRequest' }
            });
            if (response.status === 401) {
                location.assign('/pages/login/login.html?returnUrl=' + encodeURIComponent(location.pathname + location.search));
                return new Promise(() => {});
            }
            if (!response.ok) throw new Error(`Request failed (${response.status})`);
            return response.json();
        },

        async loadRooms() {
            const roomsData = await this.getJSON('/api/rooms');
            if (!Array.isArray(roomsData.rooms)) throw new Error('Invalid rooms data');
            return roomsData;
        },

        // Contacts: joined members of my other rooms, from the server.
        async loadContacts(id) {
            const contactsData = await this.getJSON(`/api/rooms/${encodeURIComponent(id)}/contacts`);
            if (!Array.isArray(contactsData)) throw new Error('Invalid contacts data');
            return contactsData;
        },

        inviteUser(id, user) {
            return gatherPost(`/api/rooms/${encodeURIComponent(id)}/invite-user`, { userId: Number(user.id.slice(1)) });
        },

        inviteEmail(id, email) {
            return gatherPost(`/api/rooms/${encodeURIComponent(id)}/invite-email`, { email });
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

    // A Gather-styled "are you sure?" box. Resolves true only when the person confirms.
    // Escape, the backdrop and "Keep invite" all close it without changes; focus returns to the button that opened it.
    function confirmDialog(title, message, confirmText) {
        return new Promise((resolve) => {
            const opener = document.activeElement;
            const scrim = element('div', 'scrim');
            const dialog = element('div', 'modal inviteConfirm');
            dialog.setAttribute('role', 'alertdialog');
            dialog.setAttribute('aria-modal', 'true');
            dialog.setAttribute('aria-labelledby', 'inviteConfirmTitle');
            dialog.setAttribute('aria-describedby', 'inviteConfirmText');
            const heading = element('h2', '', title);
            heading.id = 'inviteConfirmTitle';
            const text = element('p', 'mt8', message);
            text.id = 'inviteConfirmText';
            const keep = element('button', 'btn w', 'Keep invite');
            const confirm = element('button', 'btn k', confirmText);
            keep.type = confirm.type = 'button';
            const buttons = element('div', 'inviteConfirmButtons mt24');
            buttons.append(keep, confirm);
            dialog.append(heading, text, buttons);
            scrim.append(dialog);

            function close(result) {
                scrim.remove();
                document.body.style.overflow = '';
                document.removeEventListener('keydown', onKey);
                opener?.focus();
                resolve(result);
            }
            function onKey(event) {
                if (event.key === 'Escape') close(false);
                // Keep Tab inside the two buttons.
                if (event.key === 'Tab') {
                    event.preventDefault();
                    (document.activeElement === keep ? confirm : keep).focus();
                }
            }

            keep.addEventListener('click', () => close(false));
            confirm.addEventListener('click', () => close(true));
            scrim.addEventListener('click', (event) => { if (event.target === scrim) close(false); });
            document.addEventListener('keydown', onKey);
            document.body.append(scrim);
            document.body.style.overflow = 'hidden';
            keep.focus();
        });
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
            if (isManager() && !member.joined && member.membershipId) {
                const cancel = element('button', 'chip sm line', 'Cancel invite');
                cancel.type = 'button';
                cancel.dataset.cancelInvite = member.membershipId;
                cancel.dataset.memberName = person.name;
                cancel.setAttribute('aria-label', 'Cancel invite for ' + person.name);
                row.append(cancel);
            }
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

    // After each change the room is read again from the server, so the page shows what was saved.
    async function reloadRoom() {
        const roomsData = await repository.loadRooms();
        room = roomsData.rooms.find((candidate) => candidate.id === room.id) || room;
    }

    async function inviteUser(user) {
        if (room.members.some((member) => member.id === user.id)) {
            announce(`${user.name} is already in this room or invited.`);
            return;
        }

        await repository.inviteUser(room.id, user);
        await reloadRoom();
        announce(`${user.name} added as a pending invitation.`);
    }

    async function addEmail(email) {
        await repository.inviteEmail(room.id, email.trim().toLowerCase());
        await reloadRoom();
        announce('Invitation sent. It will be waiting when they sign in.');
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
            if (error instanceof GatherApiError) announce(error.message, true);
            else {
                console.error(error);
                announce('The invitation could not be saved. Please try again.', true);
            }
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

    members.addEventListener('click', async event => {
        const button = event.target.closest('[data-cancel-invite]');
        if (!button || button.disabled || busy || !isManager()) return;
        const sure = await confirmDialog('Cancel this invite?',
            button.dataset.memberName + ' will no longer be able to join with this invitation. You can invite them again later.',
            'Cancel invite');
        if (!sure || !button.isConnected) return;
        button.disabled = true;
        runInvitation(async () => {
            await gatherPost('/api/rooms/' + encodeURIComponent(room.id) +
                '/members/' + encodeURIComponent(button.dataset.cancelInvite) + '/revoke');
            await reloadRoom();
            announce('Invitation cancelled.');
        }).finally(() => {
            if (button.isConnected) button.disabled = false;
        });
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
        if (!actualInviteURL) return announce('Only the room manager can share the invite link.');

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
            '<div class="bar"><a class="brand" href="/start"><span class="mark"><i></i><i></i><i></i></span>Gather</a><div class="nav-links"><a href="../dashboard/dashboard.html">Dashboard</a><a class="on" aria-current="page" href="../rooms/rooms.html">Rooms</a><a href="../archive/archive.html">Archive</a><a href="../profile/profile.html">Profile</a></div><span style="width:8px"></span><button class="bell" type="button" aria-label="Notifications"><svg class="ic " viewBox="0 0 24 24" aria-hidden="true"><path d="M6 16.5V11a6 6 0 1 1 12 0v5.5l1.5 2h-15z"/><path d="M10 21h4"/></svg><s></s></button><a class="btn s" href="../create/create.html"><svg class="ic " viewBox="0 0 24 24" aria-hidden="true"><path d="M12 5v14M5 12h14"/></svg>New Gather</a><a href="../profile/profile.html" style="padding:0"><span class="av c0">' + (window.gatherCurrentUser?.initials || '') + '</span></a></div>';
        document.querySelector('#dashboardNavbar').replaceChildren(navbar);
    }

    // Members who are not the manager only see who is in the room; inviting is the manager's job.
    function showMemberView(readOnly) {
        document.querySelector('#inviteLinkSection').hidden = readOnly;
        document.querySelector('#invitePeopleSection').hidden = readOnly;
        document.querySelector('#inviteCreatedChip').hidden = readOnly;
        document.querySelector('#inviteSkip').hidden = readOnly;
        document.querySelector('#inviteHeading').textContent = readOnly ? 'Who’s coming' : 'Invite your group';
        document.querySelector('#inviteLead').textContent = readOnly
            ? 'Only the room manager can invite people. Here is everyone in this room so far.'
            : 'Share a link, or add people directly. Everyone will be asked for their own availability and preferences.';
    }

    async function start() {
        page.hidden = true;
        loadState.hidden = false;
        loadState.textContent = 'Loading your group…';

        try {
            const roomsData = await repository.loadRooms();
            await loadNavbar();

            room = roomId ? roomsData.rooms.find((room) => room.id === roomId) : roomsData.rooms[0];
            if (!room) {
                loadState.textContent = 'This Gather could not be found.';
                return;
            }
            // A real room loaded, so the create form's draft is no longer needed.
            window.GatherPreviewState?.removeItem('gather.create.draft.v1');
            users = await repository.loadContacts(room.id);
            currentUserId = roomsData.currentUserId || 'me';
            // Only the manager receives joinCode; the link is /pages/room/room.html?join=CODE.
            actualInviteURL = '';
            if (room.joinCode) {
                const link = new URL('/pages/room/room.html', location.origin);
                link.searchParams.set('join', room.joinCode);
                actualInviteURL = link.href;
            }
            document.querySelector('#inviteLink').value =
                actualInviteURL;
            document.querySelector('#inviteRoomName').textContent = room.name;
            const roomURL = `../room/room.html?room=${encodeURIComponent(room.id)}`;
            document.querySelector('#inviteSkip').href = roomURL;
            document.querySelector('#inviteContinue').href = roomURL;
            document.querySelector('#inviteAdd').disabled = !isManager();
            query.disabled = !isManager();
            showMemberView(!isManager());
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
