/* The partner application (Views/Partners/Apply.cshtml) is one form. This file shows its five steps one at a time,
   marks what is missing, and copies the answers into the card beside the form and into the review step. */
(() => {
    'use strict';
    const form = document.querySelector('#applyForm'), card = document.querySelector('#liveCard');
    const steps = [...form.querySelectorAll('[data-step]')], marks = [...form.querySelectorAll('.h-progress li')];
    const back = form.querySelector('[data-nav="back"]'), next = form.querySelector('[data-nav="next"]');
    const guide = form.elements['Form.TypeId'].value === 'guide';
    const documentTypes = ['application/pdf', 'image/jpeg', 'image/png'], documentLimit = 1024 * 1024;
    let current = 0;

    const value = name => form.elements['Form.' + name]?.value.trim() || '';
    const cityName = () => { const option = form.elements['Form.CityId'].selectedOptions[0]; return option?.value ? option.text : ''; };
    const answers = question => [...question.querySelectorAll('input:checked')].map(input => input.value);

    function show(step) {
        current = step;
        const last = step === steps.length - 1;
        steps.forEach((part, index) => { part.hidden = index !== step; part.classList.toggle('enter', index === step); });
        marks.forEach((mark, index) => { mark.className = index < step ? 'done' : index === step ? 'now' : ''; });
        back.hidden = step === 0;
        form.querySelector('[data-no-back]').hidden = step > 0;
        next.textContent = last ? 'Send my application' : 'Continue';
        next.classList.toggle('y', last);
        if (last) fillReview();
        scrollTo({ top: 0, behavior: 'instant' });
    }

    // ---------- the card and the review ----------
    function fillCard() {
        card.querySelector('[data-card="business"]').textContent = value('Business') || (guide && value('Owner')) || 'Your business name';
        card.querySelector('[data-card="city"]').textContent = cityName() || 'Your city';
        const tags = [...form.querySelectorAll('[data-question]')].flatMap(answers);
        card.querySelector('[data-card="tags"]').replaceChildren(...(tags.length ? tags : ['Your tags appear here']).map(text => {
            const chip = document.createElement('span');
            chip.className = 'chip sm';
            chip.textContent = text;
            return chip;
        }));
    }

    function fillReview() {
        const special = {
            City: cityName, Map: () => value('MapLocation') ? 'Location added' : '',
            Address: () => [value('StreetAddress'), value('Area'), cityName()].filter(Boolean).join(', ')
        };
        form.querySelectorAll('[data-review]').forEach(place => { place.textContent = (special[place.dataset.review] || (() => value(place.dataset.review)))(); });
        form.querySelectorAll('[data-review-question]').forEach(place => {
            place.textContent = answers(form.querySelector(`[data-question="${place.dataset.reviewQuestion}"]`)).join(', ');
        });
        form.querySelectorAll('[data-review-proof]').forEach(place => {
            const input = place.dataset.reviewProof && form.elements[place.dataset.reviewProof];
            place.textContent = input ? input.closest('.partner-document').querySelector('.partner-document-name').textContent
                : form.querySelector('[data-text-proof]').value;
        });
    }

    // ---------- what is missing ----------
    const rules = {
        // The same rule as the server, so a weak password does not use up one of the few codes per hour.
        password: text => text.length >= 8 && /[a-z]/.test(text) && /[A-Z]/.test(text) && /\d/.test(text),
        email: text => /^\S+@\S+\.\S+$/.test(text),
        whatsapp: text => /^\+?[\d ()-]{9,20}$/.test(text) && text.replace(/\D/g, '').length >= 9,
        map: text => Boolean(GatherPartnerLocation.url(text))
    };

    function missing(step) {
        let count = 0;
        const mark = (element, wrong) => { element.classList.toggle('bad', wrong); if (wrong) count++; };
        step.querySelectorAll('[data-required]').forEach(input => {
            const wrong = !(rules[input.dataset.required] || Boolean)(input.value.trim());
            if (input.matches('[data-map-input]')) {
                input.setAttribute('aria-invalid', String(wrong));
                if (wrong) step.querySelector('#partner-map-help').textContent = 'Enter a valid Google Maps link or coordinates to continue.';
                if (wrong) count++;
            } else mark(input.closest('.field'), wrong);
        });
        step.querySelectorAll('[data-question]').forEach(question => mark(question, !answers(question).length));
        step.querySelectorAll('[data-document]').forEach(input => {
            const wrong = !input.files.length && !input.dataset.attached;
            input.setAttribute('aria-invalid', String(wrong));
            if (wrong) { count++; input.closest('.field').querySelector('[role="status"]').textContent = 'Upload this document to continue.'; }
        });
        const consent = step.querySelector('[data-consent]');
        if (consent) mark(consent.closest('.h-consent'), !consent.checked);
        return count;
    }

    // ---------- events ----------
    form.addEventListener('input', fillCard);
    form.addEventListener('change', event => {
        const input = event.target;
        if (!input.matches('[data-document]')) return;
        const field = input.closest('.partner-document'), status = field.querySelector('[role="status"]'), file = input.files[0];
        if (!file) return;
        if (!documentTypes.includes(file.type) || !file.size || file.size > documentLimit) {
            status.textContent = 'Choose a PDF, PNG, or JPG up to 1 MB.';
            input.value = '';
            input.setAttribute('aria-invalid', String(!input.dataset.attached));
            return;
        }
        const name = field.querySelector('.partner-document-name');
        name.textContent = name.title = file.name;
        input.setAttribute('aria-invalid', 'false');
        status.textContent = 'Document attached.';
    });

    form.addEventListener('click', event => {
        const chip = event.target.closest('[data-pick]'), own = event.target.closest('[data-own-answer]');
        if (chip) pick(chip);
        if (own) askOwnAnswer(own);
        if (event.target.closest('[data-nav="back"]')) show(current - 1);
    });

    function pick(chip) {
        const question = chip.closest('[data-question]'), input = chip.querySelector('input'), chosen = !input.checked;
        if (question.dataset.multi === 'False') {
            question.querySelectorAll('[data-pick]').forEach(other => { other.classList.remove('on'); other.querySelector('input').checked = false; });
            input.checked = true;
        } else input.checked = chosen;
        chip.classList.toggle('on', input.checked);
        question.classList.remove('bad');
        fillCard();
    }

    function askOwnAnswer(button) {
        const key = button.closest('[data-question]').dataset.question;
        gatherHub.show(document.querySelector('#ownAnswerDialog').innerHTML);
        const dialog = document.querySelector('#modalHost form');
        dialog.querySelector('[data-own-label]').textContent = 'Your ' + key;
        dialog.elements.value.focus();
        gatherHub.hold();
        dialog.addEventListener('submit', event => {
            event.preventDefault();
            const text = dialog.elements.value.value.trim();
            if (!text) { dialog.querySelector('.field').classList.add('bad'); return; }
            let chip = [...button.parentElement.querySelectorAll('[data-pick]')].find(other => other.querySelector('input').value === text);
            if (!chip) {
                chip = button.parentElement.querySelector('[data-pick]').cloneNode(true);
                chip.classList.remove('on');
                chip.firstChild.textContent = text;
                chip.querySelector('input').value = text;
                chip.querySelector('input').checked = false;
                button.before(chip);
            }
            if (!chip.querySelector('input').checked) pick(chip);
            gatherHub.close();
        });
    }

    // "Continue" checks one step. The last step sends the whole form; when the server refuses it, nothing typed is lost.
    form.addEventListener('submit', async event => {
        event.preventDefault();
        if (next.disabled || missing(steps[current])) return;
        if (current === 0 && window.gatherApplyAccount) {
            next.disabled = true;
            const ready = await gatherApplyAccount.proceed();
            next.disabled = false;
            if (!ready) return;
        }
        if (current < steps.length - 1) { show(current + 1); return; }
        next.disabled = true;
        try {
            const response = await fetch(form.action, { method: 'POST', body: new FormData(form), headers: { 'X-Requested-With': 'XMLHttpRequest' } });
            const page = new DOMParser().parseFromString(await response.text(), 'text/html');
            if (response.redirected) location.assign(response.url);
            else gatherHub.toast(page.querySelector('[data-page-toast]')?.textContent || 'That didn’t go through. Refresh the page and try again.');
        } catch {
            gatherHub.toast('You seem to be offline. Check your connection and try again.');
        } finally { next.disabled = false; }
    });
})();
