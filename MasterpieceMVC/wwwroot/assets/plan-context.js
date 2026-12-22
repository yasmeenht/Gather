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
        const budgets = Object.values(room.preferences || {}).map(preference => Number(preference.budget)).filter(value => value > 0);
        const perPerson = budgets.length ? Math.min(...budgets) : Number(room.budget) || 20;
        const place = placeOverride || (['guide','events'].includes(provider.type)
            ? (provider.type === 'events' ? room.area || room.city : room.finalPlan?.name || currentPick?.name || room.area || room.city) : provider.name);
        return { roomId: room.id, name: room.name, type: room.type, occasion: occasion(room),
            place, area: provider.type === 'guide' ? currentPick?.area || room.region : provider.type === 'events' ? room.area || room.city : provider.area, city: room.type === 'tourism' ? room.region : provider.city, size,
            date: session?.date || dateISO(room), time: session?.time || time24(room),
            originalDate: dateISO(room), originalTime: time24(room),
            budget: room.type === 'other' ? room.totalBudget || perPerson * size : perPerson * size, perPersonBudget: perPerson,
            contactName: people.find(member => member.id === 'me')?.name || room.members?.[0]?.name || 'Group host',
            sessionId: session?.id || '', sessionLabel: session ? session.date + ' at ' + session.time : '',
            offer: currentPick?.offer ? {total:currentPick.estimatedSpend,scope:currentPick.why.join(' · ')} : null,
            winningProviderId:room.finalPlan?.providerId || room.recommendations?.[room.winner]?.providerId,
            stage: room.stage, preferences: room.preferences || {} };
    }

    function selections(room, key) {
        return Object.values(room.preferences || {}).flatMap(preference => preference.selections?.[key] || []);
    }

    function sessionFit(room, provider, session, activity) {
        const preferences = Object.values(room.preferences || {});
        const budgets = preferences.map(pref => Number(pref.budget)).filter(value => value > 0);
        const selected = selections(room, 'act');
        const settings = [...selections(room, 'inout'), ...selections(room, 'env')];
        const outdoor = provider.workspace.profile.environment?.includes('Outdoor') || activity.tags?.includes('Outdoor') || ['Hiking','Cycling','Water activities'].includes(provider.activityCategory);
        const hour = Number(session.time.split(':')[0]) + Number(session.time.split(':')[1]) / 60;
        const checks = [
            [20, !room.startDate || session.date >= room.startDate && (!room.endDate || session.date <= room.endDate), 'Within your date range', 'Outside your preferred dates'],
            [20, preferences.every(pref => !pref.availability?.length || pref.availability.some(slot => slot.date === session.date && hour >= slot.fromHour && hour + (activity.duration || 90) / 60 <= slot.toHour)), 'Fits the group’s available hours', 'Different from the group’s preferred hours'],
            [15, !budgets.length || activity.price <= Math.min(...budgets), 'Within the group’s budget', 'Above at least one member’s budget'],
            [15, !room.city || provider.city === room.city, 'In your preferred city', 'In a different city: ' + provider.city],
            [15, !selected.length || selected.includes('Open to anything') || selected.includes(window.GatherProviders.activityGroup(provider.activityCategory)) || selected.includes(provider.activityCategory), 'Matches your activity interests', 'A different activity to try'],
            [10, !settings.length || settings.includes('Either') || settings.includes(outdoor ? 'Outdoor' : 'Indoor'), 'Matches your preferred setting', 'Different from your preferred setting']
        ];
        return {score: 5 + checks.reduce((total, check) => total + (check[1] ? check[0] : 0), 0),
            reasons: checks.filter(check => !check[1]).map(check => check[3]).concat(checks.filter(check => check[1]).map(check => check[2]))};
    }

    function matchingSession(room, provider) {
        const size = room.members.filter(member => member.joined).length;
        const activities = provider.workspace.activities || [];
        return (provider.workspace.sessions || []).filter(session => {
            const activity = activities.find(item => item.id === session.activityId);
            return activity && activity.status !== 'paused' && activity.mod?.status !== 'hidden' &&
                size >= (activity.minGroup || 1) && size <= (activity.maxGroup || Infinity) &&
                session.status === 'open' && session.capacity - (session.booked || 0) >= size;
        }).map(session => ({...session, fit:sessionFit(room, provider, session, activities.find(item => item.id === session.activityId))}))
            .sort((a,b) => b.fit.score - a.fit.score || (a.date+a.time).localeCompare(b.date+b.time))[0] || null;
    }

    function recommendations(room, groups) {
        let picks = room.recommendations || null;
        if (!picks && room.type === 'other') picks = /study/i.test(occasion(room)) ? groups.study : groups.other;
        if (!picks && room.type === 'tourism' && room.region) {
            const ids = room.region === 'South Jordan' ? ['provider-local-25','provider-petra','provider-aqaba-coast'] :
                room.region === 'Central Jordan' ? ['provider-local-23','provider-local-21','provider-local-22'] :
                ['provider-tourism-0','provider-tourism-1','provider-tourism-2'];
            picks = ids.map((id,index) => {
                const provider = window.GatherProviders.getProvider(id);
                if (!provider) return null;   // sample ids are not in /api/providers
                return { ...groups.tourism[index], providerId:id, name:provider.name, ph:provider.photoKey,
                    area:provider.area, cat:provider.category, dist:'Within your region',
                    why:['Within '+room.region,'Fits your chosen interests','A local guide can join your chosen route'] };
            }).filter(Boolean);
            if (!picks.length) picks = null;
        }
        if (!picks && room.type === 'activity') {
            const catalog = groups.allActivities || groups.activity;
            const activities = window.GatherProviders.available('activity').filter(provider => !provider.destination && provider.planType !== 'other');
            picks = activities.map(provider => {
                const existing = catalog.find(item => window.GatherProviders.findProvider(item)?.id === provider.id);
                const template = existing || catalog[0];
                return {...template, providerId:provider.id, name:provider.name, ph:provider.photoKey || template.ph,
                    tags:provider.tags, cat:provider.category, area:provider.area};
            }).map(item => {
                const provider = window.GatherProviders.findProvider(item);
                const session = provider && matchingSession(room, provider);
                return session ? { ...item, session, match:session.fit.score,
                    hours:session.date+' · '+session.time,
                    why:session.fit.reasons.slice(0, 3),
                    scores:[['Dates & hours',session.fit.score],['Preferences',session.fit.score],['Availability',100]] } : null;
            }).filter(Boolean).sort((a,b)=>b.match-a.match).slice(0,3);
        }
        picks ||= groups[room.recsKey] || groups[room.type] || groups.activity;
        const date = new Date(dateISO(room) + 'T12:00:00Z');
        const dateDay = Number.isFinite(date.getTime())
            ? new Intl.DateTimeFormat('en', {weekday: 'short', timeZone: 'UTC'}).format(date) : '';
        return picks.map(item => {
            const provider = window.GatherProviders.findProvider(item);
            if (!provider) return item;
            const profile = provider.workspace.profile;
            const rooftop = provider.type === 'restaurant' &&
                profile.hours?.find(day => day.day === dateDay && !day.closed)?.rooftopOpen;
            const why = rooftop ? ['Rooftop opens at ' + rooftop + ' on ' + dateDay, ...(item.why || [])] : item.why;
            return { ...item, providerId:provider.id, name:provider.name, tags:provider.tags, cat:provider.category, area:item.offer?item.area:provider.area,
                price:item.offer?item.price:profile.price || item.price, why };
        });
    }

    window.GatherPlanContext = { set, snapshot, lockedWhen, recommendations, matchingSession, options:()=>currentOptions, get: () => currentRoom, occasion };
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
    // Only a distance the server measured. Empty means nobody measured it, so nothing is shown.
    distance(item) { return String(item?.dist || '').trim(); },
    place(item) {
        return [String(item?.area || '').trim(), this.city(item)].filter(Boolean).join(' · ');
    }
};

