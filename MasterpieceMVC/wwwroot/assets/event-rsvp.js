/* The room and Final Plan use the same guest RSVP controls. */
(() => {
    const responses = new Map();
    const escape = value => String(value ?? '').replace(/[&<>"']/g, char =>
        ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[char]));
    const inviteUrl = id => '/pages/invite/invite.html?room=' + encodeURIComponent(id);

    function plan(room) {
        const event = room.eventPlan;
        return `<div class="card rv"><h3>Confirmed event</h3>
            <p class="mt16"><b>${escape(event.organizer)}</b> · ${escape(room.date)} · ${event.total} JD total</p>
            <ul class="mt16">${event.lines.map(line => `<li>${escape(line.label)} × ${line.quantity}${line.note ? ' · ' + escape(line.note) : ''}</li>`).join('')}</ul></div>`;
    }

    function card(room) {
        if (!room.eventPlan) return '';
        if (room.rsvpCounts) {
            const counts = room.rsvpCounts;
            return `<div class="card rv mt32"><h3>Guest RSVPs</h3><div class="row g8 w mt16">
                <span class="chip sm mint">${counts.going} going</span><span class="chip sm line">${counts.notGoing} can’t go</span>
                <span class="chip sm lil">${counts.awaiting} awaiting reply</span></div>
                ${room.stage === 'final' ? `<a class="btn s mt16" href="${inviteUrl(room.id)}">Invite guests</a>` : ''}</div>`;
        }
        if (!room.members.some(member => member.id === 'me' && member.guest)) return '';
        const own = responses.get(room.id) ?? room.myRsvp;
        const button = (value, text) => `<button type="button" class="btn s ${own === value ? '' : 'w'}" aria-pressed="${own === value}"
            data-event-rsvp="${value}"${room.stage === 'final' ? '' : ' disabled'}>${text}</button>`;
        return `<div class="card rv mt32" data-rsvp-room="${escape(room.id)}"><h3>Your RSVP</h3>
            <div class="row g8 w mt16">${button('going','Going')}${button('not_going','Can’t go')}</div>
            <p class="sm mut mt8" data-rsvp-feedback role="status"></p></div>`;
    }

    document.addEventListener('click', async event => {
        const button = event.target.closest('[data-event-rsvp]');
        if (!button || button.disabled) return;
        const container = button.closest('[data-rsvp-room]');
        const id = container.dataset.rsvpRoom;
        const feedback = container.querySelector('[data-rsvp-feedback]');
        const choices = container.querySelectorAll('[data-event-rsvp]');
        choices.forEach(choice => choice.disabled = true);
        try {
            await gatherPost('/api/rooms/' + encodeURIComponent(id) + '/rsvp', {response: button.dataset.eventRsvp});
            responses.set(id, button.dataset.eventRsvp);
            for (const choice of choices) {
                choice.setAttribute('aria-pressed', String(choice === button));
                choice.classList.toggle('w', choice !== button);
            }
            feedback.textContent = 'RSVP saved.';
        } catch (error) { feedback.textContent = error.message; }
        finally { choices.forEach(choice => choice.disabled = false); }
    });

    window.GatherEventRsvp = {card, plan};
})();
