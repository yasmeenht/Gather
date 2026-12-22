/* The Dashboard, the Rooms list and the room page give each member the same next action. */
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

    // A pending invitation: the server marks it with myStatus, older payloads with an unjoined "me" row.
    function isInvitation(room) {
        const me = room.members.find(member => member.id === 'me');
        return room.myStatus === 'invited' || !me?.joined;
    }

    function status(room) {
        const me = room.members.find(member => member.id === 'me');
        const joined = room.members.filter(member => member.joined);
        const pending = room.members.length - joined.length;
        const submitted = joined.filter(member => member.prefs).length;
        const action = (text, cta, page, cls = 'a') => ({ text, cta, to: page + '/' + room.id, cls });

        if (room.adminStatus === 'Suspended')
            return action('Room suspended', 'Open room', 'room');
        if (isInvitation(room) && room.stage === 'done')
            return action('This Gather already happened', 'Open room', 'room', 'c');
        if (isInvitation(room))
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
            if (room.stage === 'recs')
                return action('Recommendations ready', 'See top 3', 'recs', 'c');
            // D9: only the manager starts matching, once.
            return me.host
                ? action('Everyone has submitted', 'Find the top 3', 'combine')
                : action('Everyone has submitted · waiting for the manager', 'Open room', 'room');
        }
        if (room.stage === 'vote') {
            const voted = joined.filter(member => member.voted).length;
            const count = `${voted} of ${joined.length} voted`;
            // voteOutcome comes from the server (see docs/history/api-contract-sync08.md). Without it the round counts as open.
            if (room.voteOutcome === 'winner')
                return me.host
                    ? action(`Voting closed · ${count}`, 'Lock the final plan', 'vote', 'c')
                    : action(`Voting closed · ${count}`, 'See results', 'vote', 'c');
            if (room.voteOutcome === 'revote')
                return me.host
                    ? action(`It’s a tie · ${count}`, 'Start the revote', 'vote')
                    : action(`It’s a tie · ${count}`, 'See results', 'vote');
            if (room.voteOutcome === 'managerPicks')
                return me.host
                    ? action(`Still tied · ${count}`, 'Choose the winner', 'vote')
                    : action(`Still tied · the manager is choosing`, 'See results', 'vote');
            return action(me.voted ? `You voted · ${count}` : `Your vote is needed · ${count}`,
                me.voted ? 'See voting' : 'Vote now', 'vote', 'b');
        }
        if (room.stage === 'final') return action('Final plan ready', 'View plan', 'final', 'c');
        return { text: 'Completed', cta: 'View memories', to: 'archive', cls: 'c' };
    }

    // The buttons that mean "this room is waiting for you".
    const actionsForYou = ['View invitation', 'Invite members', 'Add preferences', 'Manage invitations',
        'Find the top 3', 'See top 3', 'Event offers', 'Vote now', 'Lock the final plan', 'Start the revote',
        'Choose the winner'];

    function needsYou(room) {
        return actionsForYou.includes(status(room).cta);
    }

    window.GatherRoomActions = { destination, status, needsYou, isInvitation };
})();
