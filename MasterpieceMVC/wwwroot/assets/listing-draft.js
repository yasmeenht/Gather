/* "Draft with AI" on the partner profile: sends the notes and puts the tagline and the story in the fields to edit.
   The server answers with a small partial view (Views/Workspace/_Draft.cshtml).
   Nothing is saved until the partner changes a field. */
(() => {
    'use strict';
    document.addEventListener('submit', async event => {
        const form = event.target;
        if (form.id !== 'draftForm' || event.defaultPrevented) return;
        event.preventDefault();
        const button = event.submitter, status = document.querySelector('[data-draft-status]');
        const data = new FormData(form);
        button.disabled = true;
        status.textContent = 'Drafting…';
        try {
            const response = await fetch(form.action, { method: 'POST', body: data, headers: { 'X-Requested-With': 'XMLHttpRequest' } });
            if (response.status === 401) { location.reload(); return; }
            if (!response.ok) throw new Error();
            status.innerHTML = await response.text();
            for (const draft of status.querySelectorAll('[data-draft-for]')) {
                const field = document.querySelector(`[form="profileForm"][name="${draft.dataset.draftFor}"]`);
                if (draft.value) field.value = draft.value;
            }
        } catch {
            status.textContent = 'Couldn’t draft right now.';
        } finally {
            button.disabled = false;
        }
    });
})();
