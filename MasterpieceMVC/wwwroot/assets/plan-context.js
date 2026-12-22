/* Keep provider requests attached to the group's actual plan, rather than a second form. */
(() => {
    'use strict';
    let currentRoom = null;
    let currentPick = null;
    let currentOptions = [];

    function set(room, pick = null, options = []) {
        currentRoom = room;
        currentPick = pick;
        currentOptions = options;
    }

    function dateISO(room) {
        if (room.plannedDate) return room.plannedDate;
        if (room.finalPlan?.dateISO) return room.finalPlan.dateISO;
        if (room.startDate) return room.startDate;
        const months = ['Jan','Feb','Mar','Apr','May','Jun','Jul','Aug','Sep','Oct','Nov','Dec'];
        const match = String(room.date || '').match(/(\d{1,2})\s+([A-Za-z]{3})/);
        if (!match || !months.includes(match[2])) return '';
        return new Date().getFullYear() + '-' + String(months.indexOf(match[2]) + 1).padStart(2, '0') + '-' + match[1].padStart(2, '0');
    }

    function time24(room) {
        if (room.finalPlan?.time24) return room.finalPlan.time24;
        const match = String(room.time || '').match(/(\d{1,2}):(\d{2})\s*(AM|PM)?/i);
        if (match) {
            let hour = Number(match[1]);
            if (match[3]) hour = hour % 12 + (match[3].toUpperCase() === 'PM' ? 12 : 0);
            return String(hour).padStart(2, '0') + ':' + match[2];
        }
        const availability = Object.values(room.preferences || {}).flatMap(preference => preference.availability || []);
        return availability.length ? String(availability[0].fromHour).padStart(2, '0') + ':00' : '18:00';
    }

    function occasion(room) {
        if (room.type !== 'other') return room.type === 'tourism' ? 'Group trip' : room.type === 'activity' ? 'Group activity' : 'Group meal';
        if (room.occasion) return room.occasion;
        const values = Object.values(room.preferences || {}).flatMap(preference => preference.selections?.occasion || []);
        if (values.length) return values[0];
        if (/study|exam|project/i.test(room.name)) return 'Study session';
        if (/graduat/i.test(room.name)) return 'Graduation';
        if (/birthday/i.test(room.name)) return 'Birthday';
        return room.type === 'other' ? 'Private gathering' : room.type === 'tourism' ? 'Group trip' : 'Group visit';
    }

    // The date and time the group locked. The server refuses a restaurant or guide request for any other time.
    function lockedWhen(room = currentRoom) {
        const time = String(room?.time || '').match(/^\d{1,2}:\d{2}/) ? time24(room) : '';
        return room?.stage === 'final' && room.plannedDate && time ? { date: room.plannedDate, time } : null;
    }

    function snapshot(provider, session = null, placeOverride = '') {
        if (!currentRoom?.id) return null;
        const room = currentRoom;
        // Keep the session chosen during matching when opening a final-plan request.
        session ||= currentPick?.session || room.recommendations?.[room.winner]?.session;
        if (!session && provider.type === 'activity') {
            session = provider.workspace.sessions?.find(item => item.date === dateISO(room) && item.time === time24(room));
        }
        const people = room.members?.filter(member => member.joined) || [];
        const size = Math.max(1, people.length || room.members?.length || 1);
        const place = placeOverride || (['guide','events'].includes(provider.type)
            ? (provider.type === 'events' ? room.area || room.city : room.finalPlan?.name || currentPick?.name || room.area || room.city) : provider.name);
        return { roomId: room.id, name: room.name, type: room.type, occasion: occasion(room),
            place, area: provider.type === 'guide' ? currentPick?.area || room.region : provider.type === 'events' ? room.area || room.city : provider.area, city: room.type === 'tourism' ? room.region : provider.city, size,
            date: session?.date || dateISO(room), time: session?.time || time24(room),
            originalDate: dateISO(room), originalTime: time24(room),
            // Only an event brief has a shared budget. Members' own limits never leave the server.
            budget: room.type === 'other' ? room.totalBudget ?? null : null,
            contactName: people.find(member => member.id === 'me')?.name || room.members?.[0]?.name || 'Group host',
            sessionId: session?.id || '', sessionLabel: session ? session.date + ' at ' + session.time : '',
            winningProviderId:room.finalPlan?.providerId || room.recommendations?.[room.winner]?.providerId,
            stage: room.stage, preferences: room.preferences || {} };
    }

    window.GatherPlanContext = { set, snapshot, lockedWhen, options: () => currentOptions, get: () => currentRoom, occasion };
})();

/* Batch 10: option labels without repeats. "Levantine · Restaurant · restaurant" → "Levantine · Restaurant";
   "Rainbow Street, Amman" + city "Amman" → "Rainbow Street, Amman"; an empty area never leaves a stray "·". */
window.GatherOptionText = {
    cat(item) {
        const seen = new Set();
        return String(item?.cat || '').split('·').map((part) => part.trim()).filter((part) => {
            const key = part.toLowerCase();
            if (!part || seen.has(key)) return false;
            seen.add(key);
            return true;
        }).join(' · ');
    },
    // The city, unless the area already names it.
    city(item) {
        const area = String(item?.area || '').toLowerCase(), city = String(item?.city || '').trim();
        return city && !area.includes(city.toLowerCase()) ? city : '';
    },
    place(item) {
        return [String(item?.area || '').trim(), this.city(item)].filter(Boolean).join(' · ');
    }
};

/* What a group may read about its options. The server keeps scores, budgets and starting points private,
   because in a small group they would give away someone's answers. So this compares only facts everyone may see:
   price, time, place, rating, and which of the group's shared choices an option meets. */
window.GatherOptionFacts = (() => {
    const lower = (value) => String(value || '').trim().toLowerCase();
    // Answers that ask for nothing in particular never count as a match.
    const neutral = new Set(['open to anything', 'either', 'no preference', 'anything', 'no dietary requirements', 'none']);

    // The group's choices (already shown on the room page, without names) that this option also has.
    function sharedChoices(room, item) {
        const has = new Set([...(item.tags || []), ...String(item.cat || '').split('·')].map(lower));
        const chosen = Object.values(room.preferences?.group?.selections || {}).flat();
        return [...new Set(chosen)].filter((label) => !neutral.has(lower(label)) && has.has(lower(label)));
    }

    function price(item) {
        return item.priceChanged ? window.GatherPage.money(item.currentPricePerPerson) + ' per person now' : item.price;
    }

    // A saved option keeps the price it was matched with. Say it when the place has changed its price since.
    function priceNote(item) {
        return item.priceChanged
            ? `<p class="optionPriceNote"><b>The price has changed.</b> It is now ${window.GatherPage.money(item.currentPricePerPerson)} per person.</p>` : '';
    }

    function amount(item) {
        const value = item.priceChanged ? item.currentPricePerPerson : item.estimatedSpend;
        return value === null || value === undefined ? null : Number(value);
    }

    // Short reasons for a card: first what the server saved about the match, then facts from the page.
    // "available" is true only when the server has just checked every hard rule again.
    function reasons(room, item, options = []) {
        // The last saved reason says that the price changed; priceNote() already shows that with the amount.
        const saved = item.priceChanged ? (item.why || []).slice(0, -1) : item.why || [];
        const lines = [...saved];
        if (item.available === true) lines.push(...(saved.length ? [] : ['Fits a time when everyone is free']), 'Fits everyone’s price limit');
        const choices = sharedChoices(room, item);
        if (choices.length) lines.push('Your group asked for: ' + choices.slice(0, 4).join(', '));
        if (room.city && lower(item.city) === lower(room.city)) lines.push('In ' + room.city + ', as planned');
        // Compare prices only when none of them changed, so the numbers mean the same thing.
        const amounts = options.some((option) => option.priceChanged) ? [] : options.map(amount);
        if (amounts.length > 1 && amounts.every((value) => value !== null) &&
            amounts.filter((value) => value <= amount(item)).length === 1) lines.push('The lowest price of these options');
        return lines;
    }

    const duration = (minutes) => !minutes ? '' : minutes < 60 ? minutes + ' min'
        : Math.floor(minutes / 60) + ' h' + (minutes % 60 ? ' ' + (minutes % 60) + ' min' : '');

    // One table for the top 3 page and for a tie. Rows without any value are left out.
    function table(room, options) {
        const escape = window.GatherPage.escape;
        const rows = [
            ['Price', price],
            ['When', (item) => item.hours],
            ['How long', (item) => duration(item.durationMinutes)],
            ['Where', (item) => window.GatherOptionText.place(item)],
            ['Rating', (item) => item.rating == null ? '' : `${item.rating} (${item.reviews} reviews)`],
            ['Group choices', (item) => sharedChoices(room, item).join(', ')]
        ].map(([label, read]) => [label, options.map((item) => String(read(item) || ''))])
            .filter(([, values]) => values.some(Boolean));
        return `<div class="optionTableWrap" tabindex="0" role="region" aria-label="Compare the options"><table class="optionTable"><thead><tr><td></td>${options
            .map((item) => `<th scope="col">${escape(item.name)}</th>`).join('')}</tr></thead><tbody>${rows
            .map(([label, values]) => `<tr><th scope="row">${label}</th>${values.map((value) => `<td>${escape(value) || '–'}</td>`).join('')}</tr>`)
            .join('')}</tbody></table></div>`;
    }

    // "Best match", "2nd match", "3rd match": the saved order, without a score.
    const place = (index) => ['Best match', '2nd match', '3rd match'][index] || `#${index + 1}`;

    return { sharedChoices, price, priceNote, reasons, table, place };
})();
