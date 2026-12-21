// Q8: "Draft with AI" on the partner profile. Fills the tagline and story fields for the partner to edit;
// nothing is saved until they use the normal profile save. Suggested tags are existing Gather tags only.
(() => {
    const escapeText = (value) => String(value ?? '').replace(/[&<>"']/g, (ch) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[ch]);

    function markup(ws) {
        if (!ws?.partnerId || ws.readOnly || !['restaurant', 'activity', 'guide'].includes(ws.type)) return '';
        return `<div class="field listingDraft"><span>Need words? Write a few notes and get a draft</span>
            <textarea class="in" rows="2" maxlength="300" data-draft-notes placeholder="e.g. family grill, big terrace, vegan options, near the citadel"></textarea>
            <div class="h-row-between"><button class="btn ghost small" type="button" data-draft-run>Draft with AI</button><small role="status" data-draft-status></small></div></div>`;
    }

    function fill(key, value) {
        const field = document.querySelector(`[data-pf="${key}"]`);
        if (!field || !value) return;
        field.value = value;
        field.dispatchEvent(new Event('input', { bubbles: true }));     // keeps the workspace state in step
    }

    document.addEventListener('click', async (event) => {
        const button = event.target.closest('[data-draft-run]');
        const ws = window.HubStore?.state?.workspace;
        if (!button || !ws?.partnerId) return;
        const box = button.closest('.listingDraft');
        const status = box.querySelector('[data-draft-status]');
        button.disabled = true;
        status.textContent = 'Drafting…';
        try {
            const draft = await window.gatherPost('/api/hub/' + encodeURIComponent(ws.partnerId) + '/listing-draft',
                { highlights: box.querySelector('[data-draft-notes]').value });
            fill('tagline', draft.tagline);
            fill('description', draft.description);
            const tags = draft.tags?.length ? ` Suggested tags: ${draft.tags.map(escapeText).join(', ')}.` : '';
            status.innerHTML = draft.source === 'ai'
                ? 'Draft added. Edit it, then save your profile.' + tags
                : draft.source === 'demo'
                    ? 'Offline demo: no AI was called.' + (tags || ' No matching tags in your notes.')
                    : draft.source === 'limit'
                        ? 'You’ve used your drafts for this hour. Try again later or write your own text above.'
                        : 'AI drafting is not available right now. Write your own text above.';
        } catch (error) {
            status.textContent = error.message || 'Couldn’t draft right now.';
        } finally {
            button.disabled = false;
        }
    });

    window.GatherListingDraft = { markup };
})();
