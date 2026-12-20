/* The room and the Rooms list give each member the same next action. */
(() => {
    'use strict';

    const pages = {
        invite: 'invite/invite.html',
        room: 'room/room.html',
        prefs: 'preferences/preferences.html',
        combine: 'combine/combine.html',
        recs: 'recommendations/recommendations.html',
        vote: 'vote/vote.html',
        final: 'final/final.html',
        archive: 'archive/archive.html'
    };

    function destination(route) {
        const [page, id, step] = route.split('/');
        const query = id ? '?room=' + encodeURIComponent(id) : '';
        return '/pages/' + pages[page] + query + (step ? '&step=' + encodeURIComponent(step) : '');
    }

    function status(room) {
        const me = room.members.find(member => member.id === 'me');
        const joined = room.members.filter(member => member.joined);
        const pending = room.members.length - joined.length;
        const submitted = joined.filter(member => member.prefs).length;
        const action = (text, cta, page, cls = 'a') => ({ text, cta, to: page + '/' + room.id, cls });

        if (room.adminStatus === 'Suspended')
            return action('Room suspended', 'Open room', 'room');
        if (!me?.joined)
            return action('Invitation awaiting your response', 'View invitation', 'room');
        if (room.type === 'other' && !['final', 'done'].includes(room.stage))
            return action('Share your event and compare offers', 'Event offers', 'recs');
        if (['setup', 'prefs', 'recs'].includes(room.stage)) {
            if (room.stage === 'setup' && me.host && !pending)
                return action('Set up your Gather', 'Invite members', 'invite');
            if (!me.prefs)
                return action(`Add your preferences · ${submitted} of ${joined.length} submitted`, 'Add preferences', 'prefs');
            if (pending)
                return action(`${pending} pending ${pending === 1 ? 'invitation' : 'invitations'}`,
                    me.host ? 'Manage invitations' : 'Open room', me.host ? 'invite' : 'room');
            if (submitted < joined.length)
                return action(`Waiting for preferences · ${submitted} of ${joined.length} submitted`, 'Open room', 'room');
            if (room.stage === 'recs' && !room.recommendationsNeedRefresh)
                return action('Recommendations ready', 'See top 3', 'recs', 'c');
            return action('Everyone has submitted', 'Find the top 3', 'combine');
        }
        if (room.stage === 'vote') {
            const voted = joined.filter(member => member.voted).length;
            return action(me.voted ? `${voted} of ${joined.length} voted` : 'Your vote is needed',
                me.voted ? 'See voting' : 'Vote now', 'vote', 'b');
        }
        if (room.stage === 'final') return action('Final plan ready', 'View plan', 'final', 'c');
        return { text: 'Completed', cta: 'View memories', to: 'archive', cls: 'c' };
    }

    window.GatherRoomActions = { destination, status };
})();
