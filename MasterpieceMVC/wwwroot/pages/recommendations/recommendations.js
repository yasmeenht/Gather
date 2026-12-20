/* Gather planning: catalog data, fixed voting examples, and page rendering are separate. */
(() => {
    'use strict';
    const pageMode = 'recs';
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
        // Voting is saved by the server on Day 4; until then changes stay on this page.
        async save(room) {
            return room;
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
        async change(id, mutate) {
            const room = currentRoom?.id === id ? currentRoom : (await this.load()).rooms.find(room => room.id === id);
            if (!room) throw Error('Room not found');
            await mutate(room);
            await this.save(room);
            return room;
        }
    };
    window.GatherPlanRepository = repository;
    let projectData, people, gatherTypes, rooms;
    let recommendationGroups, currentRoom, renderPage;
    const pageState = { me: {} };
    const actionHandlers = {},
        pageInitializers = {},
        pageViews = {};
    const content = document.querySelector('#app');
    // Rendering again must cancel the previous animation timers and frame callbacks.
    let cleanupCallbacks = [],
        busy = false,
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
            '<div class="bar"><a class="brand" href="../home/home.html"><span class="mark"><i></i><i></i><i></i></span>Gather</a><div class="nav-links"><a href="../dashboard/dashboard.html">Dashboard</a><a class="on" aria-current="page" href="../rooms/rooms.html">Rooms</a><a href="../archive/archive.html">Archive</a><a href="../profile/profile.html">Profile</a></div><span style="width:8px"></span><button class="bell" type="button" aria-label="Notifications"><svg class="ic " viewBox="0 0 24 24" aria-hidden="true"><path d="M6 16.5V11a6 6 0 1 1 12 0v5.5l1.5 2h-15z"/><path d="M10 21h4"/></svg><s></s></button><a class="btn s" href="../create/create.html"><svg class="ic " viewBox="0 0 24 24" aria-hidden="true"><path d="M12 5v14M5 12h14"/></svg>New Gather</a><a href="../profile/profile.html" style="padding:0"><span class="av c0">' + (window.gatherCurrentUser?.initials || 'LH') + '</span></a></div>';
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
                          (pageMode === 'final' ? 'final' : pageMode === 'vote' ? 'vote' : 'recs')
                  ) || rooms[0];
            await loadNavbar();
            if (!currentRoom) throw Error('Gather not found');
            if (currentRoom.type === 'other') return await window.GatherProviderUI.loadEventOffers(currentRoom, content);
            if (currentRoom.stage !== 'setup' && currentRoom.stage !== 'prefs') await repository.recommendations(currentRoom);

            configurePageHelpers();
            configureIconPaths();
            configurePhotoCatalog();
            configureCombinationFeatures();
            configureRecommendationFeatures();
            configureVotingFeatures();
            configureFinalPlanFeatures();
            await configurePageRendering();
        } catch (error) {
            console.error(error);
            content.innerHTML =
                '<div class="page wrap"><h2>Gather plan</h2><p class="mt16" role="alert">We couldn’t load this plan.</p><a class="btn mt24" href="../rooms/rooms.html">Back to rooms</a></div>';
        }
    }
    // Page-local values are assigned by startup sections in their original order.
    let data, catalog, queryElement, queryElements;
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

    function openModal(markup) {
        closeModal();
        returnFocus = document.activeElement;
        const node = document.createElement('div');
        node.className = 'scrim';
        node.innerHTML =
            '<div class="modal" role="dialog" aria-modal="true">' + markup + '</div>';
        document.body.append(node);
        document.body.style.overflow = 'hidden';
        node.addEventListener('click', (event) => {
            if (event.target === node || event.target.closest('[data-close]')) closeModal();
        });
        node.querySelector('input,a,button')?.focus();
        return node;
    }

    function confetti(count) { window.GatherMotion.confetti(count); }

    function refreshPage() {
        renderPage();
    }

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

            /* ================= COMBINE ================= */
    function renderCombinationPage(id = 'r1') {
        const room2 = findRoom(id);
        const roomMembers = getRoomMembers(room2).slice(0, 6);
        const pos = [
            [-260, -200, -12],
            [240, -210, 9],
            [-300, 20, 7],
            [300, 10, -8],
            [-200, 230, -6],
            [210, 240, 10]
        ];
        const rows = [
            ['6', 'people in the room'],
            ['4', 'free on Friday'],
            ['≤20', 'JD common budget'],
            ['Outdoor', 'preferred by 4 of 6'],
            ['12', 'places still possible'],
            ['3', 'best matches']
        ];
        return `<div class="comb"><a class="chip" href="#/room/${room2.id}" style="position:absolute;left:24px;top:22px;background:#ffffff1f;color:#fff;z-index:9">${icon('back')}Room</a>
   <div class="core">${roomMembers.map((member, index) => `<div class="pc" style="--sx:${pos[index][0]}px;--sy:${pos[index][1]}px;--sr:${pos[index][2]}deg" data-pc>${renderAvatar(member, 'sm')}<div><b>${member.name.split(' ')[0]}</b><small>${['Fri 6–10 PM · 20 JD', 'Fri–Sat · 25 JD', 'Fri 7–11 PM · 20 JD', 'Sat · 35 JD', 'Fri · 22 JD', 'Fri 6–10 PM · 30 JD'][index]}</small></div></div>`).join('')}
    <div class="orb" id="orb"></div><div class="stat"><div class="cap" style="opacity:.7" id="clab">Combining ${roomMembers.length} people</div><div class="n" id="cnum">6</div></div></div>
   <div style="position:relative;z-index:3;text-align:center;margin-top:-30px"><h2 style="font-size:clamp(2rem,4vw,3.4rem)" id="chead">Gather is combining your group…</h2></div>
   <div class="funnel" id="funnel">${rows.map((item, index) => `<div class="fr" data-fr="${index}"><i>${icon('check')}</i><b>${item[0]}</b><span>${item[1]}</span></div>`).join('')}</div>
   <div class="placepile" id="pile">${['terrace', 'platter', 'cafe', 'mezze', 'falafel', 'dips', 'mideast', 'coffee2', 'market1', 'lanterns', 'icedcoffee', 'picnic'].map((key, index) => `<div class="pp ph" style="--g1:#8aa0ff;--g2:#3347FF;position:relative" data-pp="${index}">${photo(key, { w: 100, style: 'position:absolute;inset:0' })}</div>`).join('')}</div>
   <div style="position:relative;z-index:4;margin-top:34px;min-height:70px"><a class="btn y l" id="cgo" href="#/recs/${room2.id}" style="opacity:0;pointer-events:none;transition:.6s var(--spring);translate:0 20px">See the top 3 ${icon('arrow')}</a></div></div>`;
    }

    function initializeCombinationProgressAnimation(id = 'r1') {
        const room2 = findRoom(id);
        if (['setup', 'prefs'].includes(room2.stage)) room2.stage = 'recs';
        const animationTimers = [];
        const scheduleAnimationStep = (durationMs, onAnimationStep) => animationTimers.push(setTimeout(onAnimationStep, durationMs));
        registerCleanup(() => animationTimers.forEach(clearTimeout));
        const progressValues = ['6', '4', '≤20', 'Outdoor', '12', '3'],
            progressLabels = [
                'Combining 6 people',
                'Free on Friday',
                'Common budget (JD)',
                'Group wish',
                'Places still possible',
                'Best matches'
            ],
            progressHeadings = [
                'Gather is combining your group…',
                'Finding the day everyone is free…',
                'Setting the budget everyone can afford…',
                'Adding what most people wished for…',
                'Checking real places against it…',
                'Your top 3 are ready.'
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

    function renderRecommendationsPage(id = 'r1') {
        const room2 = findRoom(id);
        const recommendations = getRoomRecommendations(room2);
        const [firstItem, secondItem, color] = recommendations;
        const target = getRoomType(room2);
        return `<div class="page" style="background:linear-gradient(180deg,var(--cob) 0,var(--cob) 430px,var(--fog) 430px)"><div class="wide recs-wrap">
   <div class="row sp w g24" style="color:#fff;align-items:flex-end"><div><a class="chip" href="#/room/${room2.id}" style="background:#ffffff26;color:#fff">${icon('back')}${escapeHtml(room2.name)}</a><h1 class="rv mt24" style="font-size:clamp(3rem,7vw,6.4rem)">${room2.type === 'other' && room2.recommendations?.[0]?.offer ? 'Three offers. Your choice.' : 'Your top 3.'}</h1><p class="rv mt16" style="--i:1;font-size:1.2rem;max-width:46ch;opacity:.9">${room2.type === 'other' && room2.recommendations?.[0]?.offer ? 'Your brief is with three event managers. Compare their example offers, then vote together.' : 'Matched against your group’s dates, available places, budget and preferences.'}</p></div>
    <div class="row g8 w rv" style="--i:2">${summaryChips(room2)
            .map((item) => `<span class="chip sm" style="background:#ffffff26;color:#fff">${item}</span>`)
            .join('')}</div></div>

   <article class="rec1 mt32 rv z"><span class="chip ov" style="left:26px;top:26px;z-index:6;background:var(--but)">★ Best match for your group</span>${photo(firstItem.ph, { w: 1600, provider: firstItem, attr: window.GatherProviderUI.imageAttributes(firstItem) })}${matchBadge(firstItem.match)}
    <div class="rin"><div><span class="cap" style="opacity:.8">${escapeHtml(firstItem.cat)}</span><h2 style="font-size:clamp(2.6rem,5.6vw,5rem);margin:12px 0 16px">${escapeHtml(firstItem.name)}</h2>${window.GatherProviderUI.detailsButton(firstItem)}<div class="statrow">${[
['pin', firstItem.area],
['clock', firstItem.hours],
['wallet', firstItem.price],
['compass', room2.type === 'tourism' || !/\d/.test(firstItem.dist) ? firstItem.dist : firstItem.dist + ' away'],
['star', firstItem.rating == null ? null : firstItem.rating + ' (' + firstItem.reviews + ')']
].filter((value) => value[1])
    .map((value) => `<span class="st">${icon(value[0])}${escapeHtml(value[1])}</span>`)
    .join(
    ''
)}</div><div class="row g8 w mt16">${firstItem.tags.map((item) => `<span class="chip sm" style="background:#ffffff26;color:#fff">${item}</span>`).join('')}</div></div>
     <div><ul class="why" style="padding:0">${firstItem.why.map((width) => `<li>${escapeHtml(width)}</li>`).join('')}</ul></div></div></article>

   <div class="grid mt32" style="grid-template-columns:1fr 1fr;gap:30px;align-items:start">${[secondItem, color]
        .map(
   (item, index) =>
       `<article class="rec2 rv ${index ? 'r' : 'l'}" style="--i:${index};--hr:${index ? 1 : -1}deg;margin-top:${index ? 44 : 0}px"><div style="position:relative;min-height:300px">${photo(item.ph, { cls: 'zoom', w: 700, provider: item, style: 'position:absolute;inset:0', inner: `<div class="ov" style="left:14px;top:14px;z-index:5">${sticker('#' + (index + 2), '', 'background:#fff;color:var(--ink);--r:-6deg')}</div>` })}</div><div class="tx"><div class="row sp"><span class="cap mut" style="font-size:10px">${escapeHtml(item.cat)}</span>${matchBadge(item.match, 'sm')}</div><h3 style="font-size:1.8rem;margin:8px 0">${escapeHtml(item.name)}</h3>${window.GatherProviderUI.detailsButton(item)}<div class="sm mut">${icon('pin')} ${escapeHtml(item.area)} · ${escapeHtml(item.dist)}</div><div class="sm b mt8">${escapeHtml(item.price)}</div><ul class="why mt16" style="padding:0;font-size:14px">${item.why
           .slice(0, 3)
           .map(
               (width) =>
                   `<li class="${/above|shortens|further|Misses|Limited|Sits|Closes/i.test(width) ? 'no' : ''}">${escapeHtml(width)}</li>`
           )
                       .join('')}</ul></div></article>`
)
                       .join('')}</div>

   <div class="grid mt48" style="grid-template-columns:minmax(0,1fr) minmax(0,1fr);gap:28px;align-items:stretch">
    <div class="card rv l"><div class="row sp"><h3 style="font-size:1.8rem">Side by side</h3><span class="chip sm lil">${["groq", "fake"].includes(recommendations[0]?.rankedBy) ? "AI ranked" : "Rule ranked"}</span></div><div class="cmp mt24">${recommendations.map((item, index) => `<div><div class="row g8 b" style="margin-bottom:8px"><span style="width:12px;height:12px;border-radius:50%;background:${['var(--coral)', 'var(--cob)', 'var(--mint-d)'][index]}"></span>${escapeHtml(item.name)}</div>${item.scores.map((value) => `<div class="cr"><span>${value[0]}</span><div class="meter"><i data-w="${value[1]}" data-delay="${300 + index * 150}" style="background:${['var(--coral)', 'var(--cob)', 'var(--mint-d)'][index]}"></i></div><b>${value[1]}</b></div>`).join('')}</div>`).join('<div style="height:10px"></div>')}</div></div>
    <div class="mapbox rv r" style="min-height:420px">${mapSvg({
w: 700,
h: 520,
pins: mapPins(recommendations),
route: 'M170 300C260 260 330 250 420 200S510 280 540 340',
labels: [
    ['JABAL AMMAN', 60, 90],
    ['DOWNTOWN', 420, 460],
    ['RAINBOW ST', 300, 150]
]
})}<div class="hud" style="left:16px;top:16px">${sticker(icon('pin') + ' Where they are', '', 'background:#fff;color:var(--ink)')}</div></div></div>

   <div class="card ink mt48 rv" style="padding:36px"><div class="row sp w g24"><div><h2 style="font-size:2.4rem">${room2.recommendations?.[0]?.offer ? 'Which offer feels right?' : 'Happy with these three?'}</h2><p class="mt8" style="opacity:.8">${isRoomManager(room2) ? 'Send them to the group. Everyone gets one vote, results stay sealed until the last one lands.' : 'The host will open voting once they’re happy with the shortlist.'}</p></div><div class="row g16 w">${isRoomManager(room2) && !room2.recommendations?.[0]?.offer ? `<button class="btn w l" data-act="findnew">Find new matches</button>` : ''}<button class="btn y l" data-act="openvote" data-r="${room2.id}">Start voting ${icon('arrow')}</button></div></div></div>
  </div></div>`;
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

    function renderVotingPage(id = 'r2') {
        const room2 = findRoom(id);
        const value = getVotingStatus(room2);
        const me = room2.votes.me;
        const roomMembers = getRoomMembers(room2);

        let sealedNote;
        if (!value.complete) {
            sealedNote = `<div class="card but row g16" style="box-shadow:none;margin-top:30px;border-radius:22px">${icon('lock')}<b>Results are hidden until everyone has voted — nobody follows the crowd.</b></div>`;
        } else {
            sealedNote = '';
        }
        return `<div class="page" style="background:linear-gradient(180deg,var(--lil) 0,var(--fog) 560px)"><div class="wide">
   <a class="chip" href="#/room/${room2.id}" style="background:#fff">${icon('back')}${escapeHtml(room2.name)}</a>
   <div class="row sp w g24 mt24" style="align-items:flex-end"><div style="max-width:760px"><h1 class="rv" style="font-size:clamp(3rem,7vw,6.2rem)">Now your group decides.</h1><p class="rv mt16" style="--i:1;font-size:1.2rem">One vote each. Choices stay hidden until the last person has voted, so nobody follows the crowd.${room2.revote ? ' <b>Revote: only the tied options remain.</b>' : ''}</p></div>
    <div class="card rv z" style="min-width:min(420px,100%);rotate:1.5deg"><div class="row sp"><b class="d" style="font-size:1.6rem">${value.voted} of ${value.total} voted</b>${value.complete ? '<span class="chip mint sm">all in</span>' : ''}</div>${prog((value.voted / value.total) * 100, 'cob mt8')}<div class="row g8 w mt16">${roomMembers
            .map((member) => {
            const done = member.id in room2.votes;
            return `<span class="chip sm ${done ? 'mint' : 'line'}" style="${done ? '' : 'opacity:.6'}">${member.name.split(' ')[0]}${done ? icon('check') : ''}</span>`;
        })
                .join('')}</div></div></div>
   ${value.tie ? `<div class="card but mt32 rv" style="display:flex;gap:18px;align-items:center;justify-content:space-between;flex-wrap:wrap"><div class="row g16"><span style="font-size:44px">⚖️</span><div><h3>It’s a tie!</h3><p class="sm">${value.top.map((index) => value.R[index].name).join(' and ')} each have ${value.max} votes. Run a quick revote between them.</p></div></div><button class="btn k" data-act="revote" data-r="${room2.id}" data-top="${value.top.join(',')}">${icon('shuffle')}Revote between tied options</button></div>` : ''}
   ${value.winner !== null ? `<div class="card cob mt32 rv" style="display:flex;gap:18px;align-items:center;justify-content:space-between;flex-wrap:wrap"><div class="row g16"><span class="stamp" style="color:var(--but);font-size:1rem">winner</span><div><h3>${escapeHtml(value.R[value.winner].name)} won with ${value.counts[value.winner]} of ${value.total} votes</h3></div></div><button class="btn y l" data-act="lockplan" data-r="${room2.id}" data-w="${value.winner}">Lock the final plan ${icon('check')}</button></div>` : ''}
   <div class="vote-grid mt32">${value.R.map((item, index) => {
            const result = !value.allowed.includes(index);
            const mine = me === index;
            const winningOption = value.winner === index;
            const voters = roomMembers.filter((member) => room2.votes[member.id] === index);
            return `<article class="vcard rv z ${mine ? 'mine' : ''} ${result ? 'out' : ''} ${winningOption ? 'win' : ''}" style="--i:${index}">${photo(item.ph, { cls: 'zoom', w: 800, provider: item, attr: window.GatherProviderUI.imageAttributes(item), inner: `<span class="chip sm ov" style="left:16px;top:16px;background:#0e1630;color:#fff">${item.match}% match</span>${winningOption ? `<span class="ov" style="right:16px;top:16px">${sticker('👑 winner', '', 'background:var(--but);color:var(--ink)')}</span>` : ''}` })}
      <div class="slots">${
               value.complete
                   ? voters.map((member, key) => renderAvatar(member, 'vav', `style="--fx:${(key - 1) * 60}px"`)).join('')
                   : Array.from({ length: mine ? 1 : 0 })
                       .map(
                             () =>
                                 `<span class="vslot f" style="background:var(--ink);color:#fff;width:42px;height:42px;margin-right:-10px;border:3px solid #fff">${icon('check')}</span>`
                         )
                                     .join('')
           }</div>
      <div class="bd" style="padding-top:34px"><h3 style="font-size:1.7rem">${escapeHtml(item.name)}</h3>${window.GatherProviderUI.detailsButton(item)}<div class="sm mut mt8">${icon('pin')} ${escapeHtml(item.area)}${item.rating == null ? '' : ' · ★ ' + item.rating} · ${escapeHtml(item.price)}</div>
       <ul class="why mt16" style="padding:0;font-size:14px">${item.why
                                     .slice(0, 2)
                                     .map((width) => `<li>${escapeHtml(width)}</li>`)
                                     .join('')}</ul>
       <div class="mt16"><div class="row sp sm b"><span>${value.complete ? 'Final result' : 'Votes'}</span><span class="${value.complete ? '' : 'sealtxt'}">${value.complete ? `${value.counts[index]} · ${Math.round((value.counts[index] / value.total) * 100)}%` : '?? · ??%'}</span></div><div class="vb mt8 ${value.complete ? '' : 'sealed'}"><i ${value.complete ? `data-w="${(value.counts[index] / value.total) * 100}" data-delay="${300 + index * 200}"` : ''}></i></div></div>
       <button class="btn blk mt16 ${mine ? 'm' : 'k'}" data-act="castvote" data-r="${room2.id}" data-i="${index}" ${value.complete || result ? 'disabled' : ''}>${mine ? icon('check') + ' Your vote' : 'Vote for this'}</button></div></article>`;
        }).join('')}</div>
   ${sealedNote}
   ${isRoomManager(room2) && !value.complete ? `<div class="row g16 w mt24 sample-progress"><span class="cap">Group preview</span><p class="sm mt8">Your vote stays yours. Add sample friends’ votes to reveal the result.</p><button class="chip line" data-act="simvotes">Add sample friends’ votes</button></div>` : ''}
  </div></div>`;
    }

    function castMemberVote(button) {
        const room2 = findRoom(button.dataset.r);
        if (getVotingStatus(room2).complete) return;
        room2.votes.me = Number(button.dataset.i);
        const value = getVotingStatus(room2);
        showToast(
            value.complete
                ? 'That was the last vote — results revealed'
                : 'Vote cast — results stay sealed',
            'vote'
        );
        if (value.complete) confetti(40);
        refreshPage();
    }

    function simulateRemainingVotes(button) {
        const room2 = findRoom(button.dataset.r);
        const al = room2.revote || [0, 1, 2];
        room2.members.forEach((member, index) => {
            if (!(member.id in room2.votes))
                room2.votes[member.id] = al[index % 3 === 2 ? Math.min(1, al.length - 1) : 0];
        });
        if (getVotingStatus(room2).complete) confetti(40);
        refreshPage();
    }

    function simulateVotingTie(button) {
        const room2 = findRoom(button.dataset.r);
        const al = room2.revote || [0, 1, 2];
        const count = room2.members.length,
            host = Math.floor(count / 2);
        room2.votes = {};
        room2.members.forEach((member, index) => {
            room2.votes[member.id] =
                index < host ? al[0] : index < 2 * host ? al[1] : al[2] !== undefined ? al[2] : al[0];
        });
        refreshPage();
    }

    function restartTiedVote(button) {
        const room2 = findRoom(button.dataset.r);
        room2.revote = button.dataset.top.split(',').map(Number);
        room2.votes = {};
        showToast('Revote started — only tied options remain', 'shuffle');
        refreshPage();
    }

    function resetRoomVotes(button) {
        const room2 = findRoom(button.dataset.r);
        room2.votes = room2.id === 'r2' ? { mariam: 0, sara: 0, yasmeen: 1 } : {};
        room2.revote = null;
        refreshPage();
    }

    function lockFinalPlan(button) {
        const room2 = findRoom(button.dataset.r);
        room2.winner = Number(button.dataset.w);
        room2.stage = 'final';
        navigateToPage('final/' + room2.id);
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
        const item = recommendations[width];
        const roomMembers = getRoomMembers(room2);
        const voteCount = Object.keys(room2.votes).length || room2.members.length;
        return `<div class="page flush">
   <section class="fhero">${photo(item.ph, { w: 1800, provider: item })}<div class="wrap"><div class="row g16 w rv"><a class="chip" href="#/room/${room2.id}" style="background:#ffffff26;color:#fff">${icon('back')}${escapeHtml(room2.name)}</a><span class="chip" style="background:var(--but);color:var(--ink)">Decided by ${voteCount} people</span></div>
     <div class="hand rv mt24" style="--i:1;font-size:2.6rem;color:var(--but);rotate:-2deg">we actually decided.</div><h1 class="rv" style="--i:2;margin-top:8px">It’s ${escapeHtml(item.name)}</h1><div class="row g8 w">${window.GatherProviderUI.detailsButton(item)}${window.GatherProviderUI.serviceDiscoveryButton(room2)}${window.GatherMessages.link(room2.id)}</div>
     <p class="rv mt16" style="--i:3;font-size:1.35rem;opacity:.9">${escapeHtml(room2.date)}, ${escapeHtml(room2.time)} · ${escapeHtml(item.area)}</p><div class="row g16 mt24 w rv" style="--i:4">${renderAvatarStack(roomMembers, '', 7)}<span class="stamp" style="color:var(--but);rotate:-5deg">plan locked ✓</span></div></div></section>
   <div class="wrap" style="padding-bottom:100px"><div class="bigticket rv z"><div><div class="cap mut">Date</div><div class="v">${escapeHtml(room2.date)}</div></div><div><div class="cap mut">Time</div><div class="v">${escapeHtml(room2.time)}</div></div><div><div class="cap mut">Place</div><div class="v" style="font-size:1.45rem">${escapeHtml(item.name)}</div></div><div><div class="cap mut">Typical spend</div><div class="v">${escapeHtml(item.price)}</div></div></div>
   ${window.GatherProviderUI.planServices(room2)}
    <div class="grid mt32" style="grid-template-columns:minmax(0,1.5fr) minmax(0,1fr);gap:26px;align-items:start">
     <div class="col" style="gap:26px"><div class="card rv"><div class="row sp"><h3 style="font-size:1.9rem">Why the group landed here</h3><div class="score sm" style="rotate:8deg"><div><b>${item.match}</b><small>MATCH</small></div></div></div><ul class="why mt16" style="padding:0">${item.why.map((target) => `<li>${escapeHtml(target)}</li>`).join('')}</ul><div class="row g8 w mt16">${[item.cat, item.hours, ...item.tags].map((target) => `<span class="chip sm lil">${escapeHtml(target)}</span>`).join('')}</div></div>
      <div class="card rv" style="padding:20px"><h3 style="font-size:1.9rem;padding:6px 8px 14px">Getting there</h3><div class="mapbox" style="height:300px;box-shadow:none">${mapSvg({ w: 700, h: 360, pins: [[420, 190, '#FF6A4D', 17, '★']], route: 'M20 320C140 280 220 300 300 230S380 200 420 190', labels: [['START', 30, 300]] })}</div><div class="row g8 w mt16" style="padding:0 8px"><button class="btn" data-act="soon" data-msg="Prototype — opens directions">${icon('map')}Open directions</button>${window.GatherProviderUI.reservationButton(item, room2)}</div><p class="xs mut mt16" style="padding:0 8px">Send your plan to the provider. They confirm availability before your reservation is agreed. No payment is taken.</p></div></div>
     <div class="col" style="gap:26px"><div class="card rv"><h3 style="font-size:1.9rem">Who’s coming</h3><div class="mt16 col" style="gap:2px">${roomMembers.map((member) => `<div class="mem">${renderAvatar(member)}<b style="flex:1">${escapeHtml(member.name)}</b><span class="chip sm mint">Going</span></div>`).join('')}</div></div>
      ${room2.meet && room2.meet.on ? meetCard(room2) : ''}
      <div class="card cob rv" style="rotate:1.2deg"><h3 style="font-size:1.8rem">After it happens</h3><p class="sm mt8" style="opacity:.85">Mark the plan complete and it moves to your archive, ready for everyone’s photos.</p><button class="btn y blk mt24" data-act="complete" data-r="${room2.id}">Mark as completed ${icon('check')}</button></div></div></div></div></div>`;
    }

    function renderFinalPlanPage2() {
        confetti(70);
    }

    function completeGather(button) {
        const room2 = findRoom(button.dataset.r);
        const item = getRoomRecommendations(room2)[room2.winner == null ? 0 : room2.winner];
        room2.stage = 'done';
        if (!ARCHIVE.some((firstItem) => firstItem.id === 'a-' + room2.id))
            ARCHIVE.unshift({
                id: 'a-' + room2.id,
                name: room2.name,
                type: room2.type,
                place: item.name,
                location: item.area,
                date: '8 Oct 2026',
                mon: 'Oct 2026',
                ph: item.ph,
                members: room2.members.map((member) => member.id),
                note: 'Just happened — add the first memory.',
                photos: [
                    {
                        id: 'n1',
                        k: item.ph,
                        cap: 'We made it',
                        people: [],
                        loc: item.area,
                        lay: 'ls'
                    },
                    {
                        id: 'n2',
                        k: 'friends1',
                        cap: 'The whole crew',
                        people: [],
                        loc: item.area,
                        lay: 't'
                    }
                ]
            });
        confetti(80);
        showToast('Moved to your archive');
        navigateToPage('gallery/a-' + room2.id);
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

    function requireRoomManager(room2) {
        if (!room2.members.some((member) => member.id === memberId && member.host))
            throw Error('Only the room manager can do this');
    }

    function getJoinedMembers(room2) {
        return room2.members.filter((member) => member.joined);
    }

    function schedule() {
        const monthNames = [
            'Jan',
            'Feb',
            'Mar',
            'Apr',
            'May',
            'Jun',
            'Jul',
            'Aug',
            'Sep',
            'Oct',
            'Nov',
            'Dec'
        ];
        const dateParts = (currentRoom.date || '').match(/(\d{1,2})\s+([A-Za-z]{3})/);
        const matchedSession = getRoomRecommendations(currentRoom)[getVotingStatus(currentRoom).winner ?? 0]?.session;
        const defaultDate =
            matchedSession?.date || currentRoom.startDate ||
            (dateParts
                ? '2026-' +
                  String(monthNames.indexOf(dateParts[2]) + 1).padStart(2, '0') +
                  '-' +
                  dateParts[1].padStart(2, '0')
                : '2026-10-10');
        const dialog = openModal(
            `<div class="row sp"><h3>Lock the final plan</h3><button class="chip" data-close aria-label="Close">${icon('x')}</button></div><form id="lockForm" class="mt24"><label class="field"><span>Date</span><input class="in" id="planDate" type="date" value="${escapeHtml(defaultDate)}" ${matchedSession?'readonly':''} required></label><label class="field"><span>Time</span><input class="in" id="planTime" type="time" value="${matchedSession?.time || '20:00'}" ${matchedSession?'readonly':''} required></label><p class="planError" id="lockError" role="alert"></p><button class="btn y blk" type="submit">Lock the final plan ${icon('check')}</button></form>`
        );
        dialog.querySelector('#lockForm').addEventListener('submit', async (event) => {
            event.preventDefault();
            const dateISO = matchedSession?.date || dialog.querySelector('#planDate').value,
                time24 = matchedSession?.time || dialog.querySelector('#planTime').value,
                date = new Date(dateISO + 'T' + time24 + ':00');
            if (Number.isNaN(+date)) return;
            const updated = await change((room2) => {
                requireRoomManager(room2);
                const state = getVotingStatus(room2);
                if (state.winner === null)
                    throw Error('Everyone must vote and the tie must be resolved first');
                const winner = state.R[state.winner];
                room2.winner = state.winner;
                room2.stage = 'final';
                room2.date = new Intl.DateTimeFormat('en-GB', {
                    weekday: 'short',
                    day: 'numeric',
                    month: 'short'
                }).format(date);
                room2.time = new Intl.DateTimeFormat('en-US', {
                    hour: 'numeric',
                    minute: '2-digit'
                }).format(date);
                room2.finalPlan = {
                    candidateId: winner.id,
                    providerId: winner.providerId,
                    name: winner.name,
                    category: winner.cat,
                    area: winner.area,
                    price: winner.price,
                    dateISO,
                    time24,
                    image: window.GatherProviders.findProvider(winner)?.photos?.[0]?.url || (photoCatalog[winner.ph] ? unsplashUrl(photoCatalog[winner.ph][0], 900) : ''),
                    lockedAt: new Date().toISOString()
                };
            });
            if (updated) {
                closeModal();
                navigateToPage('final/' + currentRoom.id);
            } else
                dialog.querySelector('#lockError').textContent =
                    'The final plan could not be locked. Please check voting is complete.';
        });
    }

    // The manager opens voting on the server (round 1 with the saved top 3), then goes to the vote page.
    async function openGroupVoting2() {
        if (busy) return;
        busy = true;
        try {
            await window.gatherPost('/api/rooms/' + encodeURIComponent(currentRoom.id) + '/voting/open', {});
            navigateToPage('vote/' + currentRoom.id);
        } catch (error) {
            if (error instanceof window.GatherApiError) showToast(error.message);
            else {
                console.error(error);
                showToast('Changes could not be saved');
            }
        } finally {
            busy = false;
        }
    }

    // The manager scores the options again (for example after someone changed their wishes).
    // The server allows it only before voting starts; then the page reloads to show the new top 3.
    async function findNewMatches() {
        if (busy) return;
        busy = true;
        try {
            await window.gatherPost('/api/rooms/' + encodeURIComponent(currentRoom.id) + '/recommendations', { regenerate: true });
            location.reload();
        } catch (error) {
            if (error instanceof window.GatherApiError) showToast(error.message);
            else {
                console.error(error);
                showToast('New matches could not be found');
            }
        } finally {
            busy = false;
        }
    }

    async function castMemberVote2(button) {
        const index = Number(button.dataset.i);
        const updated = await change((room2) => {
            if (room2.stage !== 'vote') throw Error('The manager must start voting first');
            if (!room2.members.some((member) => member.id === memberId && member.joined))
                throw Error('Join the room before voting');
            const state = getVotingStatus(room2);
            if (state.complete) throw Error('Voting is complete');
            if (!state.allowed.includes(index)) throw Error('Choose a remaining option');
            room2.votes = { ...(room2.votes || {}), [memberId]: index };
        });
        if (updated && getVotingStatus(updated).complete) confetti(40);
    }

    function simulateRemainingVotes2() {
        return change((room2) => {
            requireRoomManager(room2);
            if (room2.stage !== 'vote') throw Error('Start voting first');
            const allowed = room2.revote || getRoomRecommendations(room2).map((_,index)=>index);
            getJoinedMembers(room2).forEach((member, index) => {
                if (!(member.id in room2.votes))
                    room2.votes[member.id] =
                        allowed[index % 3 === 2 ? Math.min(1, allowed.length - 1) : 0];
            });
        });
    }

    function simulateVotingTie2() {
        return change((room2) => {
            requireRoomManager(room2);
            if (room2.stage !== 'vote') throw Error('Start voting first');
            const allowed = room2.revote || getRoomRecommendations(room2).map((_,index)=>index),
                members = getJoinedMembers(room2),
                half = Math.floor(members.length / 2);
            room2.votes = {};
            members.forEach(
                (member, index) =>
                    (room2.votes[member.id] =
                        index < half
                            ? allowed[0]
                            : index < 2 * half
                              ? allowed[1]
                              : (allowed[2] ?? allowed[0]))
            );
        });
    }

    function restartTiedVote2() {
        return change((room2) => {
            requireRoomManager(room2);
            if (!getVotingStatus(room2).tie) throw Error('There is no tie to revote');
            room2.revote = getVotingStatus(room2).top;
            room2.votes = {};
        });
    }

    function resetRoomVotes2() {
        return change((room2) => {
            requireRoomManager(room2);
            if (['final', 'done'].includes(room2.stage)) throw Error('The plan is locked');
            room2.votes = {};
            room2.revote = null;
        });
    }

    function lockFinalPlan2() {
        if (isRoomManager(currentRoom)) schedule();
        else showToast('Only the manager can lock the plan');
    }

    function handlePrototypeAction(button) {
        if (pageMode === 'recs')
            return change((room2) => {
                requireRoomManager(room2);
                if (
                    ['vote', 'final', 'done'].includes(room2.stage) ||
                    Object.keys(room2.votes || {}).length
                )
                    throw Error('Shortlist cannot change after voting starts');
                const items = structuredClone(getRoomRecommendations(room2));
                items.push(items.shift());
                room2.recommendations = items;
                room2.stage = 'recs';
            });
        const selected = getRoomRecommendations(currentRoom)[currentRoom.winner ?? 0];
        if (button.dataset.msg.includes('directions'))
            window.open(
                'https://www.google.com/maps/search/?api=1&query=' +
                    encodeURIComponent(selected.name + ' ' + selected.area),
                '_blank',
                'noopener,noreferrer'
            );
        else showToast('Prototype — use the venue’s own website for reservations');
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

    async function completeGather2() {
        const updated = await change((room2) => {
            requireRoomManager(room2);
            if (room2.stage !== 'final') throw Error('Lock the plan first');
            room2.stage = 'done';
            room2.completedAt = new Date().toISOString();
            room2.archive = {
                id: 'a-' + room2.id,
                name: room2.name,
                type: room2.type,
                place: room2.finalPlan?.name || getRoomRecommendations(room2)[room2.winner ?? 0].name,
                location: room2.finalPlan?.area || room2.area,
                date: room2.date,
                members: room2.members.map((member) => member.id),
                photos: []
            };
        });
        if (updated) navigateToPage('gallery/a-' + currentRoom.id);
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
            `<span class="av c${member.c} ${className}" title="${escapeHtml(member.name)}" ${extra}>${member.id === 'me' && typeof pageState !== 'undefined' && pageState.me && pageState.me.avatar ? `<img src="${pageState.me.avatar}" alt="">` : initials(member.name)}</span>`;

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
                return [
                    members.length + ' people',
                    'Up to 20 JD',
                    'Outdoor',
                    'Quiet',
                    'Nearby'
                ];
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

    function configureCombinationFeatures() {

            /* ================= COMBINE ================= */
        pageViews.combine = renderCombinationPage;

        pageInitializers.combine = initializeCombinationProgressAnimation;
    }

    function configureRecommendationFeatures() {
        actionHandlers.eventrefresh = renderCurrentPlanningPage;

            /* ================= RECOMMENDATIONS ================= */
        mapPins = (recs) => [
            [170, 300, '#FF6A4D', 17, '1'],
            [420, 200, '#3347FF', 17, '2'],
            [540, 340, '#3FAE84', 17, '3']
        ];

        pageViews.recs = renderRecommendationsPage;
    }

    function configureVotingFeatures() {

        pageViews.vote = renderVotingPage;

        actionHandlers.castvote = castMemberVote;

        actionHandlers.simvotes = simulateRemainingVotes;

        actionHandlers.simtie = simulateVotingTie;

        actionHandlers.revote = restartTiedVote;

        actionHandlers.resetvotes = resetRoomVotes;

        actionHandlers.lockplan = lockFinalPlan;
    }

    function configureFinalPlanFeatures() {

            /* ================= FINAL PLAN ================= */
        pageViews.final = renderFinalPlanPage;

        pageInitializers.final = renderFinalPlanPage2;

        actionHandlers.complete = completeGather;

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

        actionHandlers.openvote = openGroupVoting2;
        actionHandlers.findnew = findNewMatches;

        actionHandlers.castvote = castMemberVote2;

        actionHandlers.simvotes = simulateRemainingVotes2;

        actionHandlers.simtie = simulateVotingTie2;

        actionHandlers.revote = restartTiedVote2;

        actionHandlers.resetvotes = resetRoomVotes2;

        actionHandlers.lockplan = lockFinalPlan2;

        actionHandlers.soon = handlePrototypeAction;

        actionHandlers.joinmeet = joinOnlineMeeting;

        actionHandlers.addmeet = addOnlineMeeting;

        actionHandlers.complete = completeGather2;
    }

    async function configurePageRendering() {

        renderPage = renderCurrentPlanningPage;

        if (
            pageMode === 'combine' &&
            getJoinedMembers(currentRoom).every((member) => member.prefs) &&
            ['setup', 'prefs'].includes(currentRoom.stage)
        ) {
            currentRoom = await repository.change(currentRoom.id, (room2) => {
                room2.stage = 'recs';
            });
            rooms = rooms.map((room2) => (room2.id === currentRoom.id ? currentRoom : room2));
        }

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

    /* ---------- Waiting states: why there is no top 3 yet, and the one button that helps ---------- */
    function waitingState(room) {
        if (!['setup', 'prefs', 'recs'].includes(room.stage)) return null;
        const me = room.members.find(member => member.id === 'me');
        const joined = room.members.filter(member => member.joined);
        const pending = room.members.length - joined.length;
        const submitted = joined.filter(member => member.prefs).length;
        const roomQuery = '?room=' + encodeURIComponent(room.id);
        const backToRoom = { cta: 'Back to room', href: '/pages/room/room.html' + roomQuery };
        if (pending) {
            const invitations = pending + (pending === 1 ? ' invitation' : ' invitations');
            const text = 'Gather finds the top 3 once everyone invited has accepted or declined.';
            if (me?.host)
                return { heading: 'Waiting for invitation responses', text: invitations + ' still pending. ' + text,
                    cta: 'Manage invitations', href: '/pages/invite/invite.html' + roomQuery };
            return { heading: 'Waiting for ' + invitations, text, ...backToRoom };
        }
        if (submitted < joined.length) {
            const text = submitted + ' of ' + joined.length + ' submitted. Gather finds the top 3 when everyone is done.';
            if (!me?.prefs)
                return { heading: 'Waiting for everyone’s preferences', text,
                    cta: 'Add your preferences', href: '/pages/preferences/preferences.html' + roomQuery };
            return { heading: 'Waiting for everyone’s preferences', text, ...backToRoom };
        }
        return null;
    }

    function waitingView(room, state) {
        return '<div class="page wrap"><a class="chip" href="/pages/room/room.html?room=' + encodeURIComponent(room.id) + '">← ' +
            escapeHtml(room.name) + '</a><h1 class="mt24" style="font-size:clamp(2.6rem,6vw,5rem)">' + escapeHtml(state.heading) +
            '</h1><p class="mut mt16">' + escapeHtml(state.text) + '</p><a class="btn mt32" href="' + state.href + '">' +
            escapeHtml(state.cta) + '</a></div>';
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
        if (pageMode === 'final' && !['final', 'done'].includes(currentRoom.stage)) {
            content.innerHTML =
                '<div class="page wrap"><h2>The plan isn’t locked yet</h2><p class="mt16 mut">Finish voting first.</p><a class="btn mt24" href="' +
                destination('#/vote/' + currentRoom.id) +
                '">Open voting</a></div>';
            return;
        }
        const matching = getRoomRecommendations(currentRoom);
        if (!matching.length) {
            // New preferences arrived after the top 3 were made: the server hides the old options.
            const state = waitingState(currentRoom) || (currentRoom.recommendationsNeedRefresh && {
                heading: 'New preferences arrived', text: 'Click Find the top 3 to update the options.',
                cta: 'Find the top 3', href: '/pages/combine/combine.html?room=' + encodeURIComponent(currentRoom.id) });
            if (state) { content.innerHTML = waitingView(currentRoom, state); return; }
        }
        if (['recs','vote','combine'].includes(pageMode) && !matching.length || pageMode === 'recs' && matching.length < 3) {
            content.innerHTML = window.GatherProviderUI.matchingFallback(currentRoom,matching,currentRoom.recommendationMessage);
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
        if (pageMode === 'vote') {
            content
                .querySelectorAll('[data-act=castvote]')
                .forEach(
                    (button) =>
                        (button.disabled =
                            button.disabled || currentRoom.stage !== 'vote' || !getCurrentParticipant())
                );
            if (!isRoomManager(currentRoom))
                content
                    .querySelectorAll(
                        '[data-act=simvotes],[data-act=simtie],[data-act=resetvotes],[data-act=revote],[data-act=lockplan]'
                    )
                            .forEach((button) => (button.disabled = true));
        }
        if (pageMode === 'recs') {
            const voteButton = content.querySelector('[data-act=openvote]');
            if (voteButton) voteButton.disabled = !isRoomManager(currentRoom) || ['vote', 'final', 'done'].includes(currentRoom.stage);
            const findButton = content.querySelector('[data-act=findnew]');
            if (findButton) findButton.disabled = ['vote', 'final', 'done'].includes(currentRoom.stage);
        }
        if (pageMode === 'final' && currentRoom.stage === 'done') {
            const button = content.querySelector('[data-act=complete]');
            if (button) {
                button.disabled = true;
                button.textContent = 'Completed ✓';
            }
        }
    }

    function initializeCombinationProgress() {
        if (pageMode === 'combine') {
            const members = getJoinedMembers(currentRoom);
            if (members.some((member) => !member.prefs)) {
                content.innerHTML =
                    '<div class="page wrap"><h2>Waiting for everyone’s preferences</h2><p class="mt16 mut">Your group needs to finish their answers first.</p><a class="btn mt24" href="' +
                    destination('#/room/' + currentRoom.id) +
                    '">Back to room</a></div>';
                return;
            }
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
                content.querySelector('#chead').textContent = 'Your top 3 are ready.';
            }
        }
    }

    window.GatherProviders.ready.then(initializePage);
})();
