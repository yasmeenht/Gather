/* Turning maintenance mode on closes Gather for everyone else, so the form asks first (gather-forms.js, data-confirm). */
document.addEventListener('submit', event => {
    const form = event.target;
    if (form.id !== 'settings') return;
    if (form.elements.Maintenance.checked && !form.dataset.wasPaused) form.dataset.confirm = 'Turn on maintenance mode?';
    else delete form.dataset.confirm;
}, true);
