// The group summary in words, only from what the server computed (GroupPreferenceDto).
// In a small group choices, diets, amounts or exact free hours would point at one person, so the server does not send them.
window.GatherGroupText = {
    group(room) { return room?.preferences?.group || null; },
    waitingCount(group) { return group ? Math.max(0, Number(group.joined || 0) - Number(group.submitted || 0)) : null; },
    // Is there a time when everyone is free? Known only after the last answer.
    freeDays(room) {
        const group = this.group(room), left = this.waitingCount(group);
        if (!group) return 'Waiting for preferences';
        if (left > 0) return `Waiting for ${left} more ${left === 1 ? 'answer' : 'answers'}`;
        return group.availabilityStatus === 'shared' ? 'There is a time everyone shares' : 'No time works for everyone yet';
    },
    hasSharedTime(room) { return this.group(room)?.availabilityStatus === 'shared'; },
    budget(room) {
        const group = this.group(room), left = this.waitingCount(group);
        if (!group) return 'Waiting for preferences';
        return left > 0 ? `${group.submitted} of ${group.joined} set · amounts stay private` : 'Everyone’s limit is set · amounts stay private';
    },
    area(room) {
        if (room?.area) return room.area;
        if (room?.type === 'tourism') return room.region || 'Anywhere in Jordan';
        return room?.city ? 'Anywhere in ' + room.city : 'No area set';
    },
    choices(room) { return this.group(room)?.submitted ? 'Used for the top 3 · answers stay private' : 'Waiting for preferences'; }
};
