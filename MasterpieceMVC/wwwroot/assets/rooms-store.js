/* Sample rooms plus browser-local edits, so a group's chosen type follows its journey. */
(() => {
    'use strict';
    const STORAGE_KEY = 'gather.rooms.created.v1';
    function savedRooms() {
        try {
            const saved = JSON.parse(window.GatherPreviewState.getItem(STORAGE_KEY));
            return Array.isArray(saved?.rooms) ? saved.rooms : [];
        } catch (error) { return []; }
    }
    async function saveRoom(room) {
        const rooms = savedRooms().filter(saved => saved.id !== room.id);
        rooms.push(structuredClone(room));
        window.GatherPreviewState.setItem(STORAGE_KEY, JSON.stringify({ version: 1, rooms }));
        return room;
    }
    window.GatherRoomStore = {
        merge(data) {
            const params = new URLSearchParams(location.search);
            const page = location.pathname.split('/').at(-2);
            const stages = { preferences: 'prefs', combine: 'prefs', recommendations: 'recs', vote: 'vote' };
            const selectedId = params.get('room');
            const selectedRoom = data.rooms.find(room => room.id === selectedId);
            const example = data.rooms.find(room => room.id === 'demo-created');
            // The invite screen and the ready room are separate, hardcoded examples.
            if (example && (stages[page] || (page === 'room' && params.get('view') === 'ready'))) {
                example.stage = stages[page] || 'prefs';
                example.members = [
                    {...data.people.me, host:true, joined:true, prefs:false, voted:false},
                    {...data.people.omar, host:false, joined:true, prefs:true, voted:false},
                    {...data.people.rana, host:false, joined:true, prefs:true, voted:false}
                ];
            }
            if (page === 'room' && selectedRoom && params.get('view') === 'invitation') {
                selectedRoom.stage = 'prefs';
                selectedRoom.members = [
                    {...data.people.omar, host:true, joined:true, prefs:true, voted:false},
                    {...data.people.rana, host:false, joined:true, prefs:true, voted:false},
                    {...data.people.me, host:false, joined:false, prefs:false, voted:false}
                ];
            }
            // Completion opens a fixed gallery example, without saving room changes.
            const archiveId = params.get('archive') || params.get('room');
            const completedRoom = data.rooms.find(room => 'a-' + room.id === archiveId);
            if (completedRoom) {
                completedRoom.stage = 'done';
                completedRoom.completedAt = '2026-10-14T18:00:00+03:00';
                if (completedRoom.id === 'demo-created') completedRoom.members = [data.people.me, data.people.omar, data.people.rana];
                if (completedRoom.type === 'restaurant') completedRoom.finalPlan = {name:'Sufra Terrace',area:'Rainbow Street, Amman'};
            }
            // Saved rooms override preview defaults, retaining their type, votes and winner.
            for (const saved of savedRooms()) {
                const index = data.rooms.findIndex(room => room.id === saved.id);
                if (index >= 0) data.rooms[index] = saved;
                else data.rooms.unshift(saved);
            }
            const moderation = JSON.parse(window.GatherPreviewState.getItem('gather.admin.v1') || '{"rooms":[]}');
            for (const room of data.rooms) {
                const reviewed = moderation.rooms?.find(item => item.id === room.id);
                if (reviewed) room.adminStatus = reviewed.adminStatus;
            }
            return data;
        },
        suspensionNotice(room) {
            return room?.adminStatus === 'Suspended' ? '<div class="page wrap"><h1>This room is suspended</h1><p class="mut mt16">The room is unavailable while it is under admin review.</p><a class="btn mt24" href="../rooms/rooms.html">Back to rooms</a></div>' : '';
        },
        update: saveRoom,
        create: saveRoom
    };
})();
