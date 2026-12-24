/* "Draft with AI" on the partner profile: fills the tagline and the story for the partner to edit.
   Nothing is saved until the partner changes a field. Suggested tags are existing Gather tags only. */
(() => {
    'use strict';
    const answers = {
        ai: tags => 'Draft added. Edit it, then save your profile.' + tags,
        demo: tags => 'Offline demo: no AI was called.' + (tags || ' No matching tags in your notes.'),
        limit: () => 'You’ve used your drafts for this hour. Try again later or write your own text above.'
    };

    function fill(name, value) {
        const field = document.querySelector(`[form="profileForm"][name="${name}"]`);
        if (field && value) field.value = value;
    }

    document.addEventListener('click', async event => {
        const button = event.target.closest('[data-draft-run]');
        if (!button) return;
        const box = button.closest('.listingDraft'), status = box.querySelector('[data-draft-status]');
        button.disabled = true;
        status.textContent = 'Drafting…';
        try {
            const draft = await window.gatherPost(button.dataset.draftRun, { highlights: box.querySelector('[data-draft-notes]').value });
            fill('Tagline', draft.tagline);
            fill('Description', draft.description);
            const tags = draft.tags?.length ? ` Suggested tags: ${draft.tags.join(', ')}.` : '';
            status.textContent = answers[draft.source]?.(tags) ?? 'AI drafting is not available right now. Write your own text above.';
        } catch (error) {
            status.textContent = error.message || 'Couldn’t draft right now.';
        } finally {
            button.disabled = false;
        }
    });
})();
