/* Gather planning: catalog data, fixed voting examples, and page rendering are separate. */
(() => {
    'use strict';
    const pageMode = 'vote';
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
                          ('vote')
                  ) || rooms[0];
            await loadNavbar();
            if (!currentRoom) throw Error('Gather not found');
            if (currentRoom.stage !== 'setup' && currentRoom.stage !== 'prefs') await repository.recommendations(currentRoom);
            if (['vote', 'final', 'done'].includes(currentRoom.stage)) await repository.voting(currentRoom);

            configurePageHelpers();
            configureIconPaths();
            configurePhotoCatalog();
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

    function navigateToPage(route) {
        window.GatherMotion.navigate(destination('#/' + route));
    }

            /* ================= VOTING ================= */
    // The round as the server sees it (GET /voting). Sealed until it closes: counts are null and votes holds "me" only.
    function renderVotingPage(id = 'r2') {
        const room2 = findRoom(id);
        const value = getVotingStatus(room2);
        const me = value.mine;
        const roomMembers = getRoomMembers(room2);
        const leaderNames = value.top.map((index) => escapeHtml(value.R[index]?.name)).join(' and ');

        let sealedNote;
        if (!value.complete) {
            sealedNote = `<div class="card but row g16" style="box-shadow:none;margin-top:30px;border-radius:22px">${icon('lock')}<b>Votes are secret and sealed until everyone has voted. Then the group sees the totals, never who chose what.</b></div>`;
        } else {
            sealedNote = '';
        }

        // A tie: the manager runs a revote; after a tied revote with equal match scores too, the manager picks.
        let tieCard = '';
        if (value.tie && value.managerPicks) {
            tieCard = isRoomManager(room2)
                ? `<div class="card but mt32 rv" style="display:flex;gap:18px;align-items:center;justify-content:space-between;flex-wrap:wrap"><div class="row g16"><span style="font-size:44px">⚖️</span><div><h3>It’s a tie!</h3><p class="sm">${leaderNames} each have ${value.max} votes and the same match score. You choose.</p></div></div><div class="row g8 w">${value.top.map((index) => `<button class="btn k" data-act="lockplan" data-r="${room2.id}" data-w="${index}">${icon('check')}Lock this one: ${escapeHtml(value.R[index]?.name)}</button>`).join('')}</div></div>`
                : `<div class="card but mt32 rv" style="display:flex;gap:18px;align-items:center;justify-content:space-between;flex-wrap:wrap"><div class="row g16"><span style="font-size:44px">⚖️</span><div><h3>It’s a tie!</h3><p class="sm">Still tied, same match score: the manager is choosing between ${leaderNames}.</p></div></div></div>`;
        } else if (value.tie) {
            tieCard = `<div class="card but mt32 rv" style="display:flex;gap:18px;align-items:center;justify-content:space-between;flex-wrap:wrap"><div class="row g16"><span style="font-size:44px">⚖️</span><div><h3>It’s a tie!</h3><p class="sm">${leaderNames} each have ${value.max} votes. ${isRoomManager(room2) ? 'Run a quick revote between them.' : 'The manager will start a quick revote between them.'}</p></div></div><button class="btn k" data-act="revote" data-r="${room2.id}" data-top="${value.top.join(',')}">${icon('shuffle')}Revote between tied options</button></div>`;
        }

        // Q2: on a tie, compare the tied options part by part from their saved points. C# already decided the rule.
        let headToHead = '';
        if ((value.tie || value.tieBreak === 'match') && value.top.length >= 2) {
            const tied = value.top.map((index) => value.R[index]).filter(Boolean);
            const parts = tied[0]?.explain?.parts || [];
            const sentence = value.tieBreak === 'match'
                ? 'Same votes again, so the better match wins.'
                : value.managerPicks
                    ? 'Same votes and the same match score, so the manager picks.'
                    : 'Same votes. If the revote ties too, the better match wins; if the match scores are equal as well, the manager picks.';
            headToHead = `<details class="card mt24 rv tieCompare"><summary><b>Compare the tied options</b></summary><p class="sm mt8">${sentence}</p>
              <div class="tieTableWrap"><table class="tieTable"><thead><tr><th scope="col">Part</th>${tied.map((item) => `<th scope="col">${escapeHtml(item.name)}</th>`).join('')}</tr></thead><tbody>
              ${parts.map((part) => `<tr><th scope="row">${escapeHtml(part.label)}</th>${tied.map((item) => { const mine = item.explain?.parts?.find((p) => p.part === part.part); return `<td>${mine ? `${mine.final} / ${mine.finalMax}` : '—'}</td>`; }).join('')}</tr>`).join('')}
              <tr class="tieTotal"><th scope="row">Match score</th>${tied.map((item) => `<td>${Number(item.match) || 0}</td>`).join('')}</tr></tbody></table></div></details>`;
        }

        // A tied revote broken by the best match: one line under the winner.
        let tieBreakLine = '';
        if (value.tieBreak === 'match' && value.winner !== null) {
            const scoreOf = (index) => value.matchScores[value.top.indexOf(index)];
            const others = value.top.filter((index) => index !== value.winner);
            tieBreakLine = `<p class="sm">Tie broken by best match: ${escapeHtml(value.R[value.winner]?.name)} (${scoreOf(value.winner)}) over ${others.map((index) => `${escapeHtml(value.R[index]?.name)} (${scoreOf(index)})`).join(' and ')}.</p>`;
        }

        return `<div class="page" style="background:linear-gradient(180deg,var(--lil) 0,var(--fog) 560px)"><div class="wide">
   <a class="chip" href="#/room/${room2.id}" style="background:#fff">${icon('back')}${escapeHtml(room2.name)}</a>
   <div class="row sp w g24 mt24" style="align-items:flex-end"><div style="max-width:760px"><h1 class="rv" style="font-size:clamp(3rem,7vw,6.2rem)">Now your group decides.</h1><p class="rv mt16" style="--i:1;font-size:1.2rem">One vote each, and every vote is anonymous. Only the totals appear, after the last person has voted.${value.revote ? ' <b>Revote: only the tied options remain.</b>' : ''}</p></div>
    <div class="card rv z" style="min-width:min(420px,100%);rotate:1.5deg"><div class="row sp"><b class="d" style="font-size:1.6rem">${value.voted} of ${value.total} voted</b>${value.complete ? '<span class="chip mint sm">all in</span>' : ''}</div>${prog(value.total ? (value.voted / value.total) * 100 : 0, 'cob mt8')}<div class="row g8 w mt16">${roomMembers
            .filter((member) => member.joined)
            .map((member) => {
            // Who has voted is shown; what anyone chose never is (D6).
            const done = value.votedBy.includes(member.id) || !!member.voted;
            // Q12: initials avatar + full name, so two people with the same first name can be told apart.
            return `<span class="chip sm vchip ${done ? 'mint' : 'line'}" style="${done ? '' : 'opacity:.6'}">${renderAvatar(member, 'sm')}${escapeHtml(member.name)}<span class="sr-only">${done ? ' has voted' : ' has not voted yet'}</span>${done ? icon('check') : ''}</span>`;
        })
                .join('')}</div></div></div>
   ${tieCard}${headToHead}
   ${value.winner !== null ? `<div class="card cob mt32 rv" style="display:flex;gap:18px;align-items:center;justify-content:space-between;flex-wrap:wrap"><div class="row g16"><span class="stamp" style="color:var(--but);font-size:1rem">winner</span><div><h3>${escapeHtml(value.R[value.winner].name)} won with ${value.counts[value.winner]} of ${value.total} votes</h3>${tieBreakLine}</div></div><button class="btn y l" data-act="lockplan" data-r="${room2.id}" data-w="${value.winner}">Lock the final plan ${icon('check')}</button></div>` : ''}
   <div class="vote-grid mt32${value.R.length === 2 ? ' two' : ''}">${value.R.map((item, index) => {
            const result = !value.allowed.includes(index);
            const mine = me === index;
            const winningOption = value.winner === index;
            return `<article class="vcard rv z ${mine ? 'mine' : ''} ${result ? 'out' : ''} ${winningOption ? 'win' : ''}" style="--i:${index}">${photo(item.ph, { cls: 'zoom', w: 800, provider: item, attr: window.GatherProviderUI.imageAttributes(item), inner: `<span class="chip sm ov" style="left:16px;top:16px;background:#0e1630;color:#fff">${item.match}% match</span>${winningOption ? `<span class="ov" style="right:16px;top:16px">${sticker('👑 winner', '', 'background:var(--but);color:var(--ink)')}</span>` : ''}` })}
      <div class="slots">${
               value.complete
                   ? ''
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
       <div class="mt16"><div class="row sp sm b"><span>${value.complete ? 'Final result' : 'Votes'}</span><span class="${value.complete ? '' : 'mut'}">${value.complete ? `${value.counts[index]} · ${Math.round((value.counts[index] / value.total) * 100)}%` : 'Hidden until everyone votes'}</span></div><div class="vb mt8 ${value.complete ? '' : 'sealed'}"><i ${value.complete ? `data-w="${(value.counts[index] / value.total) * 100}" data-delay="${300 + index * 200}"` : ''}></i></div></div>
       <button class="btn blk mt16 ${mine ? 'm' : 'k'}" data-act="castvote" data-r="${room2.id}" data-i="${index}" ${value.complete || result ? 'disabled' : ''}>${mine ? icon('check') + ' Your vote' : 'Vote for this'}</button></div></article>`;
        }).join('')}</div>
   ${sealedNote}
  </div></div>`;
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

    // "2026-12-12" → "Sat 12 Dec" (parsed as a local date so the day does not shift).
    function formatSessionDay(isoDate) {
        const [year, month, day] = isoDate.split('-').map(Number);
        return new Date(year, month - 1, day).toLocaleDateString('en-GB', { weekday: 'short', day: 'numeric', month: 'short' });
    }

    function schedule(winner) {
        const matchedSession = winner.session;
        const defaultDate = matchedSession?.date || currentRoom.startDate;
        // A fixed activity session decides the date and time; other plans stay inside the room's dates.
        const dateLimits = matchedSession ? 'readonly' :
            `min="${escapeHtml(currentRoom.startDate || '')}" max="${escapeHtml(currentRoom.endDate || '')}"`;
        const sessionNote = matchedSession
            ? `<p class="sm mut">This activity runs at a fixed time: ${escapeHtml(formatSessionDay(matchedSession.date))} at ${escapeHtml(matchedSession.time)}. The plan is locked for that session.</p>`
            : '';
        const dialog = openModal(
            `<div class="row sp"><h3>Lock the final plan</h3><button class="chip" data-close aria-label="Close">${icon('x')}</button></div><form id="lockForm" class="mt24">${sessionNote}<label class="field"><span>Date</span><input class="in" id="planDate" type="date" value="${escapeHtml(defaultDate)}" ${dateLimits} required></label><label class="field"><span>Time</span><input class="in" id="planTime" type="time" value="${escapeHtml(matchedSession?.time || '20:00')}" ${matchedSession?'readonly':''} required></label><p class="planError" id="lockError" role="alert"></p><button class="btn y blk" type="submit">Lock the final plan ${icon('check')}</button></form>`
        );
        const form = dialog.querySelector('#lockForm');
        const submit = form.querySelector('[type=submit]');
        const errorMessage = dialog.querySelector('#lockError');
        form.addEventListener('submit', async (event) => {
            event.preventDefault();
            if (submit.disabled) return;
            submit.disabled = true;
            errorMessage.textContent = '';
            try {
                await window.gatherPost('/api/rooms/' + encodeURIComponent(currentRoom.id) + '/final/lock', {
                    recommendationId: winner.id,
                    date: form.querySelector('#planDate').value,
                    time: form.querySelector('#planTime').value.slice(0, 5) + ':00'
                });
                closeModal();
                navigateToPage('final/' + currentRoom.id);
            } catch (error) {
                errorMessage.textContent = error.message || 'The final plan could not be locked.';
            } finally {
                submit.disabled = false;
            }
        });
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

    async function castMemberVote2(button) {
        const item = getRoomRecommendations(currentRoom)[Number(button.dataset.i)];
        if (!item) return;
        const wasComplete = getVotingStatus(currentRoom).complete;
        if (!(await votingAction('cast', { recommendationId: item.id }))) return;
        // Confetti only when the server says this vote closed the round.
        const closed = !wasComplete && getVotingStatus(currentRoom).complete;
        showToast(closed ? 'That was the last vote — the totals are in' : 'Vote cast — results stay sealed');
        if (closed) confetti(40);
    }

    async function restartTiedVote2() {
        if (await votingAction('revote')) showToast('Revote started — only tied options remain');
    }

    function lockFinalPlan2(button) {
        if (!isRoomManager(currentRoom)) return showToast('Only the manager can lock the plan');
        const state = getVotingStatus(currentRoom);
        const index = state.managerPicks ? Number(button.dataset.w) : state.winner;
        const winner = state.R[index];
        if (!winner || (state.managerPicks && !state.top.includes(index)))
            return showToast('Everyone must vote and the tie must be resolved first');
        schedule(winner);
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

    function configureVotingFeatures() {

        pageViews.vote = renderVotingPage;
    }

    function configureFinalPlanFeatures() {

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

        actionHandlers.castvote = castMemberVote2;

        actionHandlers.revote = restartTiedVote2;

        actionHandlers.lockplan = lockFinalPlan2;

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
        if (!matching.length) {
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
                        '[data-act=revote],[data-act=lockplan]'
                    )
                    // Only the manager can revote or lock; members just see the result.
                    .forEach((button) => (button.hidden = true));
        
        
    }

    function initializeCombinationProgress() {
        
    }

    window.GatherProviders.ready.then(initializePage);
})();
