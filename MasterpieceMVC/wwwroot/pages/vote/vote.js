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
        const defaultDate = matchedSession?.date || winner.suggestedDate || currentRoom.startDate;
        // The saved suggestion fits everyone's hours, so start from it instead of a guess.
        const defaultTime = matchedSession?.time || winner.suggestedTime?.slice(0, 5) || '20:00';
        // A fixed activity session decides the date and time; other plans stay inside the room's dates.
        const dateLimits = matchedSession ? 'readonly' :
            `min="${escapeHtml(currentRoom.startDate || '')}" max="${escapeHtml(currentRoom.endDate || '')}"`;
        const sessionNote = matchedSession
            ? `<p class="sm mut">This activity runs at a fixed time: ${escapeHtml(formatSessionDay(matchedSession.date))} at ${escapeHtml(matchedSession.time)}. The plan is locked for that session.</p>`
            : '';
        const dialog = openModal(
            `<div class="row sp"><h3>Lock the final plan</h3><button class="chip" data-close aria-label="Close">${icon('x')}</button></div><form id="lockForm" class="mt24">${sessionNote}<label class="field"><span>Date</span><input class="in" id="planDate" type="date" value="${escapeHtml(defaultDate)}" ${dateLimits} required></label><label class="field"><span>Time</span><input class="in" id="planTime" type="time" value="${escapeHtml(defaultTime)}" ${matchedSession?'readonly':''} required></label><p class="planError" id="lockError" role="alert"></p><button class="btn y blk" type="submit">Lock the final plan ${icon('check')}</button></form>`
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
