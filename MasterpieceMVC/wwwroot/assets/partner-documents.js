/* Verification files stay with the application in the existing browser preview store. */
(() => {
    'use strict';
    const accept = 'application/pdf,image/jpeg,image/png,application/vnd.openxmlformats-officedocument.wordprocessingml.document';
    const limit = 1024 * 1024;
    const dataUrl = /^data:(application\/pdf|image\/jpeg|image\/png|application\/vnd\.openxmlformats-officedocument\.wordprocessingml\.document);base64,[a-z0-9+/]+={0,2}$/i;
    const escape = value => String(value ?? '').replace(/[&<>"']/g, char => ({
        '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'
    })[char]);

    function valid(file) {
        return typeof file?.name === 'string' && typeof file.data === 'string' &&
            file.data.length <= Math.ceil(limit / 3) * 4 + 100 && dataUrl.test(file.data);
    }

    function field(config, existing, errors) {
        const invalid = errors.includes(config.key);
        const name = valid(existing) ? existing.name : 'No file attached';
        return `<label class="field partner-document">
            <span id="proof-label-${escape(config.key)}">${escape(config.label)}</span>
            <span class="partner-document-row">
                <span class="partner-document-name" title="${escape(name)}">${escape(name)}</span>
                <span class="partner-document-icon">
                    <input type="file" data-partner-document="${escape(config.key)}" accept="${accept}" aria-labelledby="proof-label-${escape(config.key)}" aria-describedby="proof-${escape(config.key)}" aria-invalid="${invalid}">
                    <svg aria-hidden="true" width="21" height="21" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M12 16V4m-5 5 5-5 5 5M4 16v3a1 1 0 0 0 1 1h14a1 1 0 0 0 1-1v-3"/></svg>
                </span>
            </span>
            <small id="proof-${escape(config.key)}" role="status">${invalid ? 'Upload this document to continue.' : 'PDF, DOCX, PNG, or JPG · Up to 1 MB'}</small>
        </label>`;
    }

    function review(value) {
        if (valid(value)) return `<a class="link" href="${value.data}" download="${escape(value.name)}">${escape(value.name)}</a>`;
        return typeof value === 'string' ? escape(value) : '';
    }

    document.addEventListener('change', async event => {
        const input = event.target.closest('[data-partner-document]');
        const file = input?.files[0];
        if (!file) return;
        const field = input.closest('.partner-document');
        const status = field.querySelector('[role="status"]');
        const draft = window.HubStore.state.draft;
        const key = input.dataset.partnerDocument;
        function showError(message) {
            status.textContent = message;
            input.setAttribute('aria-invalid', String(!valid(draft[key])));
            input.value = '';
        }
        if (!accept.split(',').includes(file.type) || !file.size || file.size > limit) {
            showError('Choose a PDF, DOCX, PNG, or JPG up to 1 MB.');
            return;
        }
        const next = input.closest('form').querySelector('[data-nav="next"]');
        input.disabled = true;
        next.disabled = true;
        try {
            const data = await new Promise((resolve, reject) => {
                const reader = new FileReader();
                reader.onload = () => resolve(reader.result);
                reader.onerror = reject;
                reader.readAsDataURL(file);
            });
            const documentFile = {name: file.name, data};
            if (!valid(documentFile)) throw Error('Invalid document');
            if (input.isConnected) {
                draft[key] = documentFile;
                const name = field.querySelector('.partner-document-name');
                name.textContent = name.title = file.name;
                input.setAttribute('aria-invalid', 'false');
                status.textContent = 'Document attached.';
            }
        } catch {
            showError('Couldn’t read this document.');
        } finally {
            input.disabled = false;
            const form = input.closest('form');
            if (!form.querySelector('[data-partner-document]:disabled')) next.disabled = false;
        }
    });

    window.GatherPartnerDocuments = {field, valid, review};
})();
