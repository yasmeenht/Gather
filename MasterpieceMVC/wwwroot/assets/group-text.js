// Batch 11: the group summary, only from what the server computed (GroupPreferenceDto). Never a member's own answers.
window.GatherGroupText = {
    group(room) { return room?.preferences?.group || null; },
    waitingCount(group) { return group ? Math.max(0, Number(group.joined || 0) - Number(group.submitted || 0)) : null; },
    // "Sat 26 Dec · 12:00–22:00"
    window(slot) {
        const day = new Date(String(slot.date) + 'T00:00:00');
        const label = day.toLocaleDateString('en-GB', { weekday: 'short', day: 'numeric', month: 'short' }).replace(',', '');
        const hour = (value) => String(value).padStart(2, '0') + ':00';
        return `${label} · ${hour(slot.fromHour)}–${hour(slot.toHour)}`;
    },
    // Days everyone is free: waiting, a list of windows, or an honest "none".
    freeDays(room) {
        const group = this.group(room), left = this.waitingCount(group);
        if (!group) return 'Waiting for preferences';
        if (left > 0) return `Waiting for ${left} more ${left === 1 ? 'answer' : 'answers'}`;
        const windows = group.sharedAvailability || [];
        if (!windows.length) return 'No time works for everyone yet';
        const shown = windows.slice(0, 3).map((slot) => this.window(slot)).join(', ');
        return windows.length > 3 ? `${shown} +${windows.length - 3} more` : shown;
    },
    freeDayCount(room) {
        const group = this.group(room);
        return group && !this.waitingCount(group) ? (group.sharedAvailability || []).length : null;
    },
    budget(room) {
        const group = this.group(room), left = this.waitingCount(group);
        if (!group) return 'Waiting for preferences';
        return `${Number(group.budget)} JD each` + (left > 0 ? ` (${group.submitted} of ${group.joined} answered)` : '');
    },
    area(room) {
        const group = this.group(room);
        const anywhere = room?.type === 'tourism' ? room.region || 'Anywhere in Jordan' : room?.city ? 'Anywhere in ' + room.city : 'No area set';
        if (room?.area) return room.area;
        if (!group || group.areaStatus === 'waiting') return anywhere;
        if (group.areaStatus === 'shared' && group.area) return group.area + ' (everyone chose it)';
        if (group.areaStatus === 'mixed') return 'Members chose different areas';
        return anywhere;
    },
    diet(room, chosen) {
        const status = this.group(room)?.dietStatus;
        if (status === 'none') return 'No dietary requirements';
        if (status === 'selected') return chosen || 'Dietary needs given';
        return 'Waiting for preferences';
    }
};
