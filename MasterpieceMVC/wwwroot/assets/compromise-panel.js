// C09: compromise options for the manager when the group is stuck (few or no options).
// Read-only: the buttons only open pages; nobody's answers change here. Pages mount it for the manager only (the server answers 403 to anyone else).
(() => {
    const escapeText = (value) => String(value ?? '').replace(/[&<>"']/g, (ch) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[ch]);
    const action = (factId, roomId) => {
        const room = encodeURIComponent(roomId);
        if (factId === 'time') return `<a class="btn s w" href="../room/room.html?room=${room}">Remind members to add days</a>`;
        if (factId === 'budget' || factId === 'requirements' || factId.startsWith('diet-')) return `<a class="btn s w" href="../combine/combine.html?room=${room}">Review my answers</a>`;
        return '';
    };

    async function mount(container, roomId) {
        if (!container || roomId == null) return;
        let data;
        try {
            const response = await fetch('/api/ai/rooms/' + encodeURIComponent(roomId) + '/compromise',
                { headers: { Accept: 'application/json', 'X-Requested-With': 'XMLHttpRequest' } });
            if (!response.ok) return;
            data = await response.json();
        } catch { return; }
        if (!data.options?.length) return;
        const section = document.createElement('section');
        section.className = 'card compromise mt24';
        section.setAttribute('aria-labelledby', 'compromiseTitle');
        section.innerHTML = `<div class="row sp w g8"><h2 id="compromiseTitle" style="font-size:1.8rem">Ways to get unstuck</h2><span class="chip sm">${data.source === 'ai' ? 'Worded by AI · checked by Gather' : 'Found by Gather'}</span></div>
            <p class="sm mut mt8">Only you see this. Nothing changes until people update their own answers.</p>
            <ol class="compromiseList mt16">${data.options.map((option) => `<li><b>${escapeText(option.title)}</b><p class="sm mt4">${escapeText(option.text)}${option.adds ? ` <span class="chip sm">+${Number(option.adds)} ${Number(option.adds) === 1 ? 'place' : 'places'}</span>` : ''}</p>${action(option.factId, roomId)}</li>`).join('')}</ol>`;
        container.append(section);
    }

    window.GatherCompromise = { mount };
})();
