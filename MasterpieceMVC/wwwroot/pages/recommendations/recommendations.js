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
            room.wishSummary = payload.wishSummary || [];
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
    let currentRoom,
        renderPage;
    const pageState = { me: {} };
    const actionHandlers = {},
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
                          ('recs')
                  ) || rooms[0];
            await loadNavbar();
            if (!currentRoom) throw Error('Gather not found');
            if (currentRoom.type === 'other') return await window.GatherProviderUI.loadEventOffers(currentRoom, content);
            // Opening the page only reads the saved shortlist; it never starts matching.
            await repository.recommendations(currentRoom);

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

    function navigateToPage(route) {
        window.GatherMotion.navigate(destination('#/' + route));
    }

    // Since Batch 15 Gather calculates every score and orders by it; the AI may only adjust how much each part counts.
    // Older saved results have no scoringMethod: there the AI gave the points and chose the order, so they keep their old words.
    const isCalculated = (item) => item?.explain?.scoringMethod === 'deterministic';

    // Honest source label (C05/F3): only a live model answer mentions the AI.
    function rankingBadge(item) {
        if (item?.rankedBy === 'fake') return 'Demo ranking (offline)';
        if (item?.rankedBy !== 'groq') return 'Rule ranked';
        if (!isCalculated(item)) return 'AI ranked';
        return item.explain.moved.length ? 'Priorities adjusted by AI' : 'Priorities checked by AI';
    }

    // C06 "Why these 3": the saved rule numbers next to the final numbers. Collapsed by default (details/summary).
    // Q4: manager-only fairness meter. Numbers from Gather's checks; nobody is named.
    const fairness = new Map();
    async function loadFairness(roomId) {
        if (!fairness.has(roomId)) {
            fairness.set(roomId, fetch('/api/ai/rooms/' + encodeURIComponent(roomId) + '/fairness', { headers: { Accept: 'application/json', 'X-Requested-With': 'XMLHttpRequest' } })
                .then((response) => response.ok ? response.json() : null).catch(() => null));
        }
        const data = await fairness.get(roomId);
        const host = content.querySelector('#fairPanel');
        if (!host || !data?.options?.length) return;
        host.innerHTML = `<div class="row sp w g8"><h2 style="font-size:1.6rem">How fair are these?</h2><span class="chip sm">Only you see this</span></div>
            <p class="sm mt8">${escapeHtml(data.sentence)}</p>
            <div class="whyTableWrap"><table class="whyTable mt16"><thead><tr><th scope="col">Option</th><th scope="col">Average fit</th><th scope="col">Lowest fit</th></tr></thead><tbody>
            ${data.options.map((o) => `<tr><th scope="row">${escapeHtml(o.title)}</th><td>${Number(o.average)}%</td><td>${Number(o.lowest)}%</td></tr>`).join('')}</tbody></table></div>
            <p class="xs mut mt8">Fit = how many of four checks pass for each person: free then, within their budget, one of their interests, their setting.</p>`;
        host.hidden = false;
    }

    // The saved note is technical ("main: HTTP 429 · backup: timeout"). Members get the meaning; admins see the note in AI health.
    function rankingNote(item) {
        const note = item.explain?.note;
        if (!note) return '';
        if (item.rankedBy === 'fake') return 'Offline demo: no AI was called.';
        if (item.rankedBy === 'groq') {
            if (!note.includes('backup model')) return '';
            return `Gather’s second AI model ${isCalculated(item) ? 'answered' : 'made this ranking'} because the first was not available.`;
        }
        if (/AI ranking is off/.test(note)) return isCalculated(item) ? 'The AI was off, so the priorities were not adjusted.' : 'AI ranking was off.';
        return isCalculated(item) ? 'The AI was not available, so the priorities were not adjusted.' : 'The AI was not available, so Gather’s rules chose the order.';
    }

    // What decided these results, in one paragraph.
    function methodText(item) {
        const checks = 'Gather’s rules check every place against your group’s dates, hours, budget, city, interests and setting. ';
        if (item.rankedBy === 'groq' && !isCalculated(item)) return checks + 'The AI then chose the order and gave its own points for each part, so the match percentage comes from the AI. Gather checked that every part stayed within its limit. The rules decided which places were allowed and wrote the short reasons.';
        if (!isCalculated(item)) return checks + 'No AI changed these numbers.';
        const scored = 'Gather calculated every score and put the highest first. ';
        if (item.rankedBy !== 'groq') return checks + scored + 'No AI adjusted the points.';
        return checks + scored + (item.explain.moved.length
            ? 'From the group’s wishes, the AI adjusted how much each part counts, by 5 points at most and equally for every place. It did not score or choose any place.'
            : 'The AI read the group’s wishes and left the importance of each part as it was. It did not score or choose any place.');
    }

    function whyPanel(room2, recommendations, sameScore) {
        if (!recommendations.some((item) => item.explain)) return '';
        const count = recommendations.length;
        const first = recommendations[0];
        const calculated = isCalculated(first);
        const aiUsed = first.rankedBy === 'groq';
        const note = rankingNote(first);
        const hasTie = !sameScore && calculated && recommendations.some((item, index) => index && item.match === recommendations[index - 1].match);
        const finalHeading = aiUsed ? (calculated ? 'After AI priorities' : 'AI') : 'Final';
        const wishes = room2.wishSummary || [];
        const differs = sameScore
            ? `<p class="mt16"><b>${count === 2 ? 'Both' : `All ${count}`} options score the same.</b> They differ in place, price and time: compare the cards above.${calculated ? ' Equal scores are ordered by earliest date, then time, then name.' : ''}</p>`
            : hasTie ? '<p class="sm mut mt16">Equal scores are ordered by earliest date, then time, then name.</p>' : '';
        const option = (item, index) => {
            const why = item.explain;
            if (!why) return '';
            const rows = why.parts.map((part) => `<tr><th scope="row">${escapeHtml(part.label)}</th><td>${part.rule} / ${part.ruleMax}</td><td>${part.final} / ${part.finalMax}</td></tr>`).join('');
            const moved = why.moved.length
                ? `<p class="sm b mt16">${calculated ? 'What the AI adjusted, for every place' : 'How much each part could count'}</p><ul class="sm mt8">${why.moved.map((move) => `<li>${escapeHtml(move.label)}: ${move.from} → ${move.to} points · ${escapeHtml(move.reason)}</li>`).join('')}</ul>`
                : '';
            return `<details class="whyOption mt16"><summary><b>#${index + 1} ${escapeHtml(item.name)}</b>${sameScore ? '' : ` · ${item.match}%`}</summary>
                <table class="whyTable mt16"><thead><tr><th scope="col">Part</th><th scope="col">Rules</th><th scope="col">${finalHeading}</th></tr></thead>
                <tbody>${rows}<tr><th scope="row">Base</th><td>${why.basePoints}</td><td>${why.basePoints}</td></tr><tr class="whyTotal"><th scope="row">Total</th><td>${why.ruleTotal}</td><td>${item.match}</td></tr></tbody></table>${moved}</details>`;
        };
        return `<section class="card mt48 rv whyPanel" aria-labelledby="whyHeading"><div class="row sp w g16"><h3 id="whyHeading" style="font-size:1.8rem">${count === 1 ? 'Why this one' : `Why these ${count}`}</h3><span class="chip sm lil">${rankingBadge(first)}</span></div>
            <p class="sm mut mt8">${methodText(first)}</p>
            ${note ? `<p class="sm mut mt8">${escapeHtml(note)}</p>` : ''}
            ${wishes.length ? `<p class="sm b mt16">How we read the wishes</p><ul class="sm mt8">${wishes.map((line) => `<li>${escapeHtml(line)}</li>`).join('')}</ul>` : ''}
            ${differs}${recommendations.map(option).join('')}</section>`;
    }

    // The heading uses the real number of saved options (C06).
    function topHeading(count) {
        return count === 1 ? 'Your best match.' : `Your top ${count}.`;
    }

    function renderRecommendationsPage(id = 'r1') {
        const room2 = findRoom(id);
        const recommendations = getRoomRecommendations(room2);
        const [firstItem, secondItem, color] = recommendations;
        // C06: when every option scores the same, a % says nothing; the panel says what differs instead.
        const sameScore = recommendations.length > 1 && recommendations.every((item) => item.match === firstItem.match);
        const badge = (value, cls) => sameScore ? '' : matchBadge(value, cls);
        const target = getRoomType(room2);
        return `<div class="page" style="background:linear-gradient(180deg,var(--cob) 0,var(--cob) 430px,var(--fog) 430px)"><div class="wide recs-wrap">
   <div class="row sp w g24" style="color:#fff;align-items:flex-end"><div><a class="chip" href="#/room/${room2.id}" style="background:#ffffff26;color:#fff">${icon('back')}${escapeHtml(room2.name)}</a><h1 class="rv mt24" style="font-size:clamp(3rem,7vw,6.4rem)">${topHeading(recommendations.length)}</h1><p class="rv mt16" style="--i:1;font-size:1.2rem;max-width:46ch;opacity:.9">Matched against your group’s dates, available places, budget and preferences.</p></div>
    <div class="row g8 w rv" style="--i:2">${summaryChips(room2)
            .map((item) => `<span class="chip sm" style="background:#ffffff26;color:#fff">${item}</span>`)
            .join('')}</div></div>

   <article class="rec1 mt32 rv z"><span class="chip ov" style="left:26px;top:26px;z-index:6;background:var(--but)">★ Best match for your group</span>${photo(firstItem.ph, { w: 1600, provider: firstItem, attr: window.GatherProviderUI.imageAttributes(firstItem) })}${badge(firstItem.match)}
    <div class="rin"><div><span class="cap" style="opacity:.8">${escapeHtml(window.GatherOptionText.cat(firstItem))}</span><h2 style="font-size:clamp(2.6rem,5.6vw,5rem);margin:12px 0 16px">${escapeHtml(firstItem.name)}</h2>${window.GatherProviderUI.detailsButton(firstItem)}<div class="statrow">${[
['pin', firstItem.area],
['clock', firstItem.hours],
['wallet', firstItem.price],
['compass', window.GatherOptionText.city(firstItem) || null],
['star', firstItem.rating == null ? null : firstItem.rating + ' (' + firstItem.reviews + ')']
].filter((value) => value[1])
    .map((value) => `<span class="st">${icon(value[0])}${escapeHtml(value[1])}</span>`)
    .join(
    ''
)}</div><div class="row g8 w mt16">${firstItem.tags.map((item) => `<span class="chip sm" style="background:#ffffff26;color:#fff">${item}</span>`).join('')}</div></div>
     <div><ul class="why" style="padding:0">${firstItem.why.map((width) => `<li>${escapeHtml(width)}</li>`).join('')}</ul></div></div></article>

   <div class="grid mt32" style="grid-template-columns:1fr 1fr;gap:30px;align-items:start">${[secondItem, color].filter(Boolean)
        .map(
   (item, index) =>
       `<article class="rec2 rv ${index ? 'r' : 'l'}" style="--i:${index};--hr:${index ? 1 : -1}deg;margin-top:${index ? 44 : 0}px"><div style="position:relative;min-height:300px">${photo(item.ph, { cls: 'zoom', w: 700, provider: item, style: 'position:absolute;inset:0', inner: `<div class="ov" style="left:14px;top:14px;z-index:5">${sticker('#' + (index + 2), '', 'background:#fff;color:var(--ink);--r:-6deg')}</div>` })}</div><div class="tx"><div class="row sp"><span class="cap mut" style="font-size:10px">${escapeHtml(window.GatherOptionText.cat(item))}</span>${badge(item.match, 'sm')}</div><h3 style="font-size:1.8rem;margin:8px 0">${escapeHtml(item.name)}</h3>${window.GatherProviderUI.detailsButton(item)}<div class="sm mut">${icon('pin')} ${escapeHtml(window.GatherOptionText.place(item))}</div>${item.hours ? `<div class="sm mut mt8 optionWhen">${icon('clock')} ${escapeHtml(item.hours)}</div>` : ''}<div class="sm b mt8">${escapeHtml(item.price)}</div><ul class="why mt16" style="padding:0;font-size:14px">${item.why
           .slice(0, 3)
           .map(
               (width) =>
                   `<li class="${/above|shortens|further|Misses|Limited|Sits|Closes/i.test(width) ? 'no' : ''}">${escapeHtml(width)}</li>`
           )
                       .join('')}</ul></div></article>`
)
                       .join('')}</div>

   <div class="grid mt48" style="grid-template-columns:minmax(0,1fr) minmax(0,1fr);gap:28px;align-items:stretch">
    <div class="card rv l"><div class="row sp"><h3 style="font-size:1.8rem">Side by side</h3><span class="chip sm lil">${rankingBadge(recommendations[0])}</span></div><div class="cmp mt24">${recommendations.map((item, index) => `<div><div class="row g8 b" style="margin-bottom:8px"><span style="width:12px;height:12px;border-radius:50%;background:${['var(--coral)', 'var(--cob)', 'var(--mint-d)'][index]}"></span>${escapeHtml(item.name)}</div>${item.scores.map((value) => `<div class="cr"><span>${value[0]}</span><div class="meter"><i data-w="${value[1]}" data-delay="${300 + index * 150}" style="background:${['var(--coral)', 'var(--cob)', 'var(--mint-d)'][index]}"></i></div><b>${value[1]}</b></div>`).join('')}</div>`).join('<div style="height:10px"></div>')}</div></div>
    <div class="mapbox rv r" style="min-height:420px">${mapSvg({
w: 700,
h: 520,
pins: mapPins(recommendations),
// Batch 10: a schematic, not a map. Each pin is labelled with that option's own area; no invented streets or route.
labels: mapPins(recommendations).slice(0, recommendations.length).map(([x, y], index) =>
    [escapeHtml(String(recommendations[index].area || recommendations[index].dist || '').split(',')[0].toUpperCase().slice(0, 24)), Math.max(12, x - 70), y + 40])
})}<div class="hud" style="left:16px;top:16px">${sticker(icon('pin') + ' Where they are · not to scale', '', 'background:#fff;color:var(--ink)')}</div></div></div>

   ${whyPanel(room2, recommendations, sameScore)}${isRoomManager(room2) ? '<section class="card mt24 fairPanel" id="fairPanel" hidden aria-live="polite"></section>' : ''}

   <div class="card ink mt48 rv" style="padding:36px"><div class="row sp w g24"><div><h2 style="font-size:2.4rem">${recommendations.length === 3 ? 'Happy with these three?' : 'Happy with the shortlist?'}</h2><p class="mt8" style="opacity:.8">${isRoomManager(room2) ? 'Send them to the group. Everyone gets one vote, results stay sealed until the last one lands.' : 'The host will open voting once they’re happy with the shortlist.'}</p></div><div class="row g16 w"><button class="btn y l" data-act="openvote" data-r="${room2.id}">Start voting ${icon('arrow')}</button></div></div></div>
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

        pageViews.recs = renderRecommendationsPage;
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

        actionHandlers.openvote = openGroupVoting2;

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
        
        const matching = getRoomRecommendations(currentRoom);
        const waiting = window.GatherPlanWaiting.state(currentRoom);
        if (waiting) { content.innerHTML = window.GatherPlanWaiting.view(currentRoom, waiting); return; }
        if (!matching.length || matching.length < 3) {
            content.innerHTML = window.GatherProviderUI.matchingFallback(currentRoom,matching,currentRoom.recommendationMessage);
            const sameScore = matching.length > 1 && matching.every((item) => item.match === matching[0].match);
            if (matching.length) content.querySelector('.page').insertAdjacentHTML('beforeend', whyPanel(currentRoom, matching, sameScore));
            // Advice for a stuck group makes no sense once the group is voting or finished.
            if (!['vote', 'final', 'done'].includes(currentRoom.stage)) window.GatherCompromise?.mount(content, currentRoom.id);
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
        
        {
            if (isRoomManager(currentRoom)) loadFairness(currentRoom.id);
            const voteButton = content.querySelector('[data-act=openvote]');
            if (voteButton) voteButton.disabled = !isRoomManager(currentRoom) || ['vote', 'final', 'done'].includes(currentRoom.stage);
            // Only the manager opens voting; members read the line above it instead.
            if (voteButton) voteButton.hidden = !isRoomManager(currentRoom);
        }
        
    }

    function initializeCombinationProgress() {
        
    }

    window.GatherProviders.ready.then(initializePage);
})();
