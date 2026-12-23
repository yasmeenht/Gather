// forms.js
/* Shared modal helpers: a form modal and a confirm modal. They live in #modalHost,
   outside #hub, so re-drawing the screen never wipes an open modal. */
(() => {
    'use strict';
    const { esc } = HubVisuals, host = document.querySelector('#modalHost');
    let current = null; // the open form: its config and any uploaded photo

    function fieldHtml(field, values) {
        const value = values[field.key] ?? '', label = `<span>${esc(field.label)}</span>`, error = `<em>${esc(field.err || 'Required')}</em>`;
        if (field.type === 'textarea') return `<label class="field">${label}<textarea class="in" name="${field.key}" rows="3" ${field.max ? `maxlength="${field.max}"` : ''} placeholder="${esc(field.ph || '')}">${esc(value)}</textarea>${error}</label>`;
        if (field.type === 'select') return `<label class="field">${label}<select class="in" name="${field.key}">${field.options.map(option => { const [v, text] = [].concat(option).length > 1 ? option : [option, option]; return `<option value="${esc(v)}" ${String(value) === String(v) ? 'selected' : ''}>${esc(text)}</option>`; }) .join('')}</select>${field.required ? error : ''}</label>`;
        if (field.type === 'checkbox') return `<label class="h-consent"><input type="checkbox" name="${field.key}" ${value ? 'checked' : ''}> ${esc(field.label)}</label>`;
        if (field.type === 'file') return `<label class="field">${label}<input class="in" type="file" name="${field.key}" accept="image/*"></label>`;
        return `<label class="field">${label}<input class="in" name="${field.key}" type="${field.type || 'text'}" ${field.step ? `step="${field.step}"` : ''} ${field.min !== undefined ? `min="${field.min}"` : ''} value="${esc(value)}" placeholder="${esc(field.ph || '')}">${error}</label>`;
    }

    function show(html) { host.innerHTML = `<div class="h-scrim" data-ui="bg"><div class="h-modal" role="dialog" aria-modal="true">${html}</div></div>`; }
    function close() { host.innerHTML = ''; current = null; }

    // openForm({ title, hand, fields, values, submitLabel, onSave(values) })
    function openForm(config) {
        current = { config, upload: config.values?.url || '' };
        const renderField = field => fieldHtml(field, config.values || {});
        const required = config.fields.filter(field => field.required);
        const optional = config.fields.filter(field => !field.required);
        show(`<form novalidate class="${config.formClass || ''}"><div class="h-modal-head" style="background:var(--tc,#3347FF)"><span class="hand">${esc(config.hand || '')}</span><h2>${esc(config.title)}</h2></div>
            <div class="h-modal-body">${config.compact ? '<div class="menu-modal-fields">' + required.map(renderField).join('') + '</div><details class="menu-modal-optional"><summary>Optional item details</summary>' + optional.map(renderField).join('') + '</details>' : config.fields.map(renderField).join('')}
            <div class="h-actions"><button type="button" class="btn ghost" data-ui="close">Cancel</button><button class="btn">${esc(config.submitLabel || 'Save')}</button></div></div></form>`);
        host.querySelector('input,textarea,select')?.focus();
    }

    function confirm({ title, message, yesLabel = 'Yes, do it', onYes }) {
        current = { onYes };
        show(`<div class="h-modal-head" style="background:#d6361b"><h2>${esc(title)}</h2></div><div class="h-modal-body"><p>${esc(message)}</p>
            <div class="h-actions"><button class="btn ghost" data-ui="close">Keep it</button><button class="btn danger" data-ui="yes">${esc(yesLabel)}</button></div></div>`);
    }

    function info(html) { current = null; show(`<div class="h-modal-body">${html}<div class="h-actions"><span></span><button class="btn ghost" data-ui="close">Close</button></div></div>`); }

    host.addEventListener('click', event => {
        const action = event.target.closest('[data-ui]')?.dataset.ui;
        if (action === 'close' || (action === 'bg' && event.target.matches('[data-ui="bg"]'))) close();
        if (action === 'yes') { const done = current.onYes; close(); done(); }
        if (event.target.closest('[data-ws]')) close(); // buttons inside info modals that navigate
    });
    host.addEventListener('change', event => {
        if (event.target.type !== 'file' || !event.target.files[0]) return;
        current.upload = event.target.files[0];
    });
    host.addEventListener('submit', event => {
        if (!current?.config) return;
        event.preventDefault();
        const form = event.target, values = {}; let valid = true;
        current.config.fields.forEach(field => {
            const element = form.elements[field.key]; let value;
            if (field.type === 'checkbox') value = element.checked;
            else if (field.type === 'file') value = current.upload;
            else if (field.type === 'number') {
                if (!field.required && element.value === '') {
                    values[field.key] = null;
                    return;
                }
                value = parseFloat(element.value);
            }
            else value = element.value.trim();
            const empty = field.type === 'number' ? !(value > (field.min ?? -Infinity) - 1e-9) || Number.isNaN(value) : (field.required && !value);
            if ((field.required && empty) || (field.type === 'number' && (!Number.isFinite(value) || (field.min !== undefined && value < field.min))) || (field.type === 'email' && value && !element.validity.valid)) { valid = false; element.closest('.field')?.classList.add('bad'); }
            values[field.key] = value;
        });
        if (!valid) return;
        const save = current.config.onSave; close(); save(values);
    });
    document.addEventListener('keydown', event => { if (event.key === 'Escape') close(); });
    window.HubUI = { openForm, confirm, info, close };
})();
