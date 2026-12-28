/* The dashboard is drawn by Views/Dashboard/Index.cshtml. A long list starts with its first rows; a button shows the others in place. */
(() => {
    'use strict';
    for (const list of document.querySelectorAll('[data-shown]')) {
        const rest = [...list.children].slice(Number(list.dataset.shown));
        // A button that would reveal one or two rows is not worth a press.
        if (rest.length < 3) continue;
        rest.forEach(row => { row.hidden = true; });
        const more = document.createElement('button');
        more.type = 'button';
        more.className = 'dashMore';
        more.textContent = `Show ${rest.length} more`;
        more.setAttribute('aria-controls', list.id);
        more.addEventListener('click', () => {
            rest.forEach(row => { row.hidden = false; });
            more.remove();
            rest[0].focus({ preventScroll: true });
        });
        list.after(more);
    }
})();
