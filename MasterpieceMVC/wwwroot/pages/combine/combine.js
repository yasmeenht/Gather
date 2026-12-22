/* Gather planning page: loads the room from the server, then draws it. */
(() => {
    'use strict';
    const pageMode = 'combine';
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
        // Rooms, members and who has submitted come from the server (no other member's own answers).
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
        // The room's saved shortlist. GET only reads; POST { generate: true } is the manager's Find the top 3 (D9).
        async recommendations(room, generate = false) {
            const url = '/api/rooms/' + encodeURIComponent(room.id) + '/recommendations';
            let payload;
            if (generate) payload = await window.gatherPost(url, { generate: true });
            else {
                const response = await fetch(url, { headers: { Accept: 'application/json', 'X-Requested-With': 'XMLHttpRequest' } });
                if (!response.ok) throw Error('Request failed (' + response.status + ')');
                payload = await response.json();
            }
            room.recommendations = payload.items || [];
            room.recommendationMessage = payload.message || '';
            room.candidateCount = payload.candidates;
            // waiting, ready, saved, noCandidates or event.
            room.recommendationState = payload.state || 'saved';
            return room.recommendations;
        }
    };
    window.GatherPlanRepository = repository;
    let projectData, people, gatherTypes, rooms;
    let currentRoom,
        renderPage;
    const pageState = { me: {} };
    const actionHandlers = {},
        pageInitializers = {},
        pageViews = {};
    const content = document.querySelector('#app');
    // Rendering again must cancel the previous animation timers and frame callbacks.
    let cleanupCallbacks = [],
        returnFocus;
    const registerCleanup = (callback) => cleanupCallbacks.push(callback);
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
            '<div class="bar"><a class="brand" href="/"><span class="mark"><i></i><i></i><i></i></span>Gather</a><div class="nav-links"><a href="../dashboard/dashboard.html">Dashboard</a><a class="on" aria-current="page" href="../rooms/rooms.html">Rooms</a><a href="../archive/archive.html">Archive</a><a href="../profile/profile.html">Profile</a></div><span style="width:8px"></span><button class="bell" type="button" aria-label="Notifications"><svg class="ic " viewBox="0 0 24 24" aria-hidden="true"><path d="M6 16.5V11a6 6 0 1 1 12 0v5.5l1.5 2h-15z"/><path d="M10 21h4"/></svg><s></s></button><a class="btn s" href="../create/create.html"><svg class="ic " viewBox="0 0 24 24" aria-hidden="true"><path d="M12 5v14M5 12h14"/></svg>New Gather</a><a href="../profile/profile.html" aria-label="Your profile" style="padding:0"><span class="av c0">' + (window.gatherCurrentUser?.initials || '') + '</span></a></div>';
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
                          ('recs')
                  ) || rooms[0];
            await loadNavbar();
            if (!currentRoom) throw Error('Gather not found');
            // Opening the page only reads the saved shortlist; it never starts matching.
            await repository.recommendations(currentRoom);

            configurePageHelpers();
            configureIconPaths();
            configurePhotoCatalog();
            configureCombinationFeatures();
            configureFinalPlanFeatures();
            await configurePageRendering();
        } catch (error) {
            console.error(error);
            content.innerHTML =
                '<div class="page wrap"><h2>Gather plan</h2><p class="mt16" role="alert">We couldn’t load this plan. Check your connection, then try again.</p><div class="row g8 w mt24"><button class="btn" onclick="location.reload()">Try again</button><a class="btn w" href="../rooms/rooms.html">Back to rooms</a></div></div>';
        }
    }
    // Page-local values are assigned by startup sections in their original order.
    let data,
        queryElement,
        queryElements;
    let escapeHtml, clamp;
    let iconPaths, icon, photoCatalog, fallbackArtwork;
    let person, unsplashUrl, renderAvatar;
    let getRoomType;
    let getRoomMembers, sticker, prog;
    let findRoom, memberId;
    let getRoomRecommendations;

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

            /* ================= COMBINE ================= */
    // Real numbers for the combine animation: joined members, the group's lowest budget and its first wish.
    // "Free on", "places still possible" and "best matches" come with the top 3 (step 6).
    function combineFacts(room2) {
        const group = room2.preferences?.group;
        const wish = Object.values(group?.selections || {}).flat()[0];
        return {
            people: String(getJoinedMembers(room2).length),
            budget: group ? '≤' + Number(group.budget) : '—',
            // Batch 11: days on which every member is free, computed by the server once everyone has answered.
            days: String(window.GatherGroupText.freeDayCount(room2) ?? '—'),
            wish: wish || '—',
            // 1 or 2 options can be a valid result too.
            ready: readyText(getRoomRecommendations(room2).length)
        };
    }

    function readyText(count) {
        return count === 1 ? 'Your best match is ready.' : 'Your top ' + count + ' are ready.';
    }

    function renderCombinationPage(id = 'r1') {
        const room2 = findRoom(id);
        const facts = combineFacts(room2);
        const roomMembers = getRoomMembers(room2).filter((member) => member.joined).slice(0, 6);
        const pos = [
            [-260, -200, -12],
            [240, -210, 9],
            [-300, 20, 7],
            [300, 10, -8],
            [-200, 230, -6],
            [210, 240, 10]
        ];
        const rows = [
            [facts.people, 'people in the room'],
            [facts.days, facts.days === '1' ? 'day everyone is free' : 'days everyone is free'],
            [facts.budget, 'JD common budget'],
            [facts.wish, 'a group wish'],
            [String(room2.candidateCount ?? getRoomRecommendations(room2).length), 'places still possible'],
            [String(getRoomRecommendations(room2).length), 'best matches']
        ];
        return `<div class="comb"><a class="chip" href="#/room/${room2.id}" style="position:absolute;left:24px;top:22px;background:#ffffff1f;color:#fff;z-index:9">${icon('back')}Room</a>
   <div class="core">${roomMembers.map((member, index) => `<div class="pc" style="--sx:${pos[index][0]}px;--sy:${pos[index][1]}px;--sr:${pos[index][2]}deg" data-pc>${renderAvatar(member, 'sm')}<div><b>${escapeHtml(member.name.split(' ')[0])}</b><small>${member.prefs ? 'Submitted ✓' : 'Waiting'}</small></div></div>`).join('')}
    <div class="orb" id="orb"></div><div class="stat"><div class="cap" style="opacity:.7" id="clab">Combining ${roomMembers.length} people</div><div class="n" id="cnum">${facts.people}</div></div></div>
   <div style="position:relative;z-index:3;text-align:center;margin-top:-30px"><h2 style="font-size:clamp(2rem,4vw,3.4rem)" id="chead" aria-level="1">Gather is combining your group…</h2></div>
   <div class="funnel" id="funnel">${rows.map((item, index) => `<div class="fr" data-fr="${index}"><i>${icon('check')}</i><b>${item[0]}</b><span>${item[1]}</span></div>`).join('')}</div>
   <div class="placepile" id="pile">${['terrace', 'platter', 'cafe', 'mezze', 'falafel', 'dips', 'mideast', 'coffee2', 'market1', 'lanterns', 'icedcoffee', 'picnic'].map((key, index) => `<div class="pp ph" style="--g1:#8aa0ff;--g2:#3347FF;position:relative" data-pp="${index}">${photo(key, { w: 100, style: 'position:absolute;inset:0' })}</div>`).join('')}</div>
   <div style="position:relative;z-index:4;margin-top:34px;min-height:70px"><a class="btn y l" id="cgo" href="#/recs/${room2.id}" style="opacity:0;pointer-events:none;transition:.6s var(--spring);translate:0 20px">See the options ${icon('arrow')}</a></div></div>`;
    }

    function initializeCombinationProgressAnimation(id = 'r1') {
        const room2 = findRoom(id);
        const animationTimers = [];
        const scheduleAnimationStep = (durationMs, onAnimationStep) => animationTimers.push(setTimeout(onAnimationStep, durationMs));
        registerCleanup(() => animationTimers.forEach(clearTimeout));
        const facts = combineFacts(room2);
        const progressValues = [facts.people, facts.days, facts.budget, facts.wish, String(room2.candidateCount ?? getRoomRecommendations(room2).length), String(getRoomRecommendations(room2).length)],
            progressLabels = [
                'Combining ' + facts.people + ' people',
                'Days everyone is free',
                'Common budget (JD)',
                'Group wish',
                'Places still possible',
                'Best matches'
            ],
            progressHeadings = [
                'Gather is combining your group…',
                'Finding the day everyone is free…',
                'Using the lowest budget as the limit…',
                'Adding what most people wished for…',
                'Checking real places against it…',
                facts.ready
            ];
        scheduleAnimationStep(1000, () => queryElements('[data-pc]').forEach((element) => element.classList.add('go')));
        const placeCards = queryElements('[data-pp]');
        const keep = [0, 1, 2],
            dropAt = { 1: [8, 9, 10, 11], 3: [5, 6, 7], 4: [3, 4] };
        [0, 1, 2, 3, 4, 5].forEach((index) => {
            scheduleAnimationStep(1700 + index * 1300, () => {
                queryElements('.fr').forEach((element, innerIndex) => {
                    element.classList.toggle('on', innerIndex <= index);
                    element.classList.toggle('cur', innerIndex === index);
                });
                const count = queryElement('#cnum');
                count.textContent = progressValues[index];
                count.style.fontSize = progressValues[index].length > 3 ? 'clamp(3rem,8vw,6rem)' : '';
                queryElement('#clab').textContent = progressLabels[index].toUpperCase();
                queryElement('#chead').textContent = progressHeadings[index];
                (dropAt[index] || []).forEach((key) => placeCards[key] && placeCards[key].classList.add('out'));
                if (index === 4)
                    placeCards.forEach((item, key) => {
                        if (![0, 1, 2, 3, 4].includes(key)) item.classList.add('out');
                    });
                if (index === 5) {
                    placeCards.forEach((item, key) => {
                        item.classList.toggle('out', !keep.includes(key));
                        item.classList.toggle('win', keep.includes(key));
                    });
                    queryElement('#orb').classList.add('done');
                    confetti(60);
                    const continueButton = queryElement('#cgo');
                    continueButton.style.opacity = 1;
                    continueButton.style.pointerEvents = 'auto';
                    continueButton.style.translate = '0 0';
                }
            });
        });
    }

            /* ================= VOTING ================= */
    function getVotingStatus(room2) {
        const recommendations = getRoomRecommendations(room2),
            allowed = room2.revote || recommendations.map((_,index)=>index);
        const total = room2.members.length,
            entries = Object.entries(room2.votes || {});
        const voted = entries.length,
            complete = voted === total;
        const counts = recommendations.map(()=>0);
        entries.forEach(([, value]) => counts[value]++);
        const maximumVisible = Math.max(...counts);
        const leadingOptions = counts.map((color, index) => (color === maximumVisible ? index : -1)).filter((index) => index >= 0);
        const isTie = complete && leadingOptions.length > 1;
        let winner;
        if (complete && !isTie) {
            winner = leadingOptions[0];
        } else {
            winner = null;
        }
        return { R: recommendations, allowed, total, voted, complete, counts, max: maximumVisible, top: leadingOptions, tie: isTie, winner };
    }

    function getJoinedMembers(room2) {
        return room2.members.filter((member) => member.joined);
    }

    function configurePageHelpers() {
/* ================= GATHER — core ================= */
        queryElement = (selector, rootElement = document) => rootElement.querySelector(selector);
        queryElements = (selector, rootElement = document) => [...rootElement.querySelectorAll(selector)];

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

        getRoomType = (room2) => gatherTypes[room2.type] || gatherTypes.other;

        getRoomMembers = (room2) => room2.members.map((member) => ({ ...person(member.id), ...member }));

        sticker = (text, classes = '', style = '') =>
            `<span class="sticker ${classes}" style="${style}">${text}</span>`;

        prog = (preference, className = '') => `<div class="prog ${className}"><i data-w="${preference}"></i></div>`;

        findRoom = (id) => rooms.find((room) => room.id === id) || currentRoom;

        memberId = projectData.currentUserId || 'me';

        // Saved rows from the server; an item without a photo uses its room type's photo.
        getRoomRecommendations = (room2) =>
            (room2.recommendations || []).map((item) => ({ ...item, ph: item.ph || getRoomType(room2)?.ph }));
    }

    function configureCombinationFeatures() {

            /* ================= COMBINE ================= */
        pageViews.combine = renderCombinationPage;

        pageInitializers.combine = initializeCombinationProgressAnimation;
    }

    function configureFinalPlanFeatures() {

            // Count eligible members and allowed options only; ties remain sealed until complete.
        getVotingStatus = (room2) => {
            const recommendations = getRoomRecommendations(room2),
                allowed = room2.revote || recommendations.map((_,index)=>index),
                getJoinedMembers2 = room2.members.filter((member) => member.joined),
                recordIds = new Set(getJoinedMembers2.map((member) => member.id));
            const entries = Object.entries(room2.votes || {}).filter(
                ([id, value]) => recordIds.has(id) && allowed.includes(value)
            );
            const total = getJoinedMembers2.length,
                voted = entries.length,
                complete = total > 0 && voted === total,
                counts = [0, 0, 0];
            entries.forEach(([, value]) => counts[value]++);
            const maximumVisible = Math.max(...allowed.map((index) => counts[index])),
                leadingOptions = allowed.filter((index) => counts[index] === maximumVisible),
                isTie = complete && leadingOptions.length > 1,
                winner = complete && !isTie ? leadingOptions[0] : null;
            return { R: recommendations, allowed, total, voted, complete, counts, max: maximumVisible, top: leadingOptions, tie: isTie, winner };
        };

        // Find the top 3, Continue without pending invitees, Try again and Check again (assets/plan-waiting.js).
        actionHandlers.plan = (button) => window.GatherPlanWaiting.handle(button, currentRoom, reloadPlanningRoom);
    }

    // Re-read the room and its saved shortlist from the server, then draw the page again.
    async function reloadPlanningRoom() {
        const fresh = (await repository.load()).rooms.find((room) => room.id === currentRoom.id);
        if (fresh) Object.assign(currentRoom, fresh);
        try {
            await repository.recommendations(currentRoom);
        } catch (error) {
            console.error(error);
            currentRoom.planError = { heading: 'We couldn’t load the shortlist', text: 'Check your connection and try again.',
                actions: [{ label: 'Check again', plan: 'reload' }] };
        }
        renderPage();
    }

    async function configurePageRendering() {

        renderPage = renderCurrentPlanningPage;

        content.addEventListener('click', (event) => {
            const button = event.target.closest('[data-act]');
            if (button && !button.disabled) actionHandlers[button.dataset.act]?.(button);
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
        
        const matching = getRoomRecommendations(currentRoom);
        const waiting = window.GatherPlanWaiting.state(currentRoom);
        if (waiting) { content.innerHTML = window.GatherPlanWaiting.view(currentRoom, waiting); return; }
        if ((!matching.length)) {
            content.innerHTML = window.GatherProviderUI.matchingFallback(currentRoom,matching,currentRoom.recommendationMessage); if (currentRoom.members?.some((member) => member.id === 'me' && member.host)) window.GatherCompromise?.mount(content, currentRoom.id);
            initializePlanningMarkup(); return;
        }
        window.GatherPlanContext.set(currentRoom, matching[currentRoom.winner ?? 0], matching);
        content.innerHTML = pageViews[pageMode](currentRoom.id);
        content.classList.add('planContent');
        initializePlanningMarkup();
        updatePlanningControls();
        initializeCombinationProgress();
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
    }

    function initializeCombinationProgress() {
        pageInitializers.combine(currentRoom.id);
            if (matchMedia('(prefers-reduced-motion: reduce)').matches) {
                cleanupCallbacks.forEach((clean) => clean());
                cleanupCallbacks = [];
                const button = content.querySelector('#cgo');
                if (button) {
                    button.style.opacity = 1;
                    button.style.pointerEvents = 'auto';
                    button.style.translate = '0';
                }
                content.querySelector('#chead').textContent = readyText(getRoomRecommendations(currentRoom).length);
            }
    }

    window.GatherProviders.ready.then(initializePage);
})();
