/* Partner subscription page backed by the signed-in owner’s subscriptions. */
(() => {
    'use strict';

    const $ = selector => document.querySelector(selector);
    const escape = value => String(value ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
    const day = iso => iso ? new Date(iso + 'T12:00:00').toLocaleDateString('en-GB', { day: 'numeric', month: 'short', year: 'numeric' }) : '—';
    const money = price => price ? price + ' JD' : 'Free';
    const labels = { pending: ['Waiting for Gather', 'but'], active: ['Active', 'mint'], scheduled: ['Starts later', 'lil'], expired: ['Ended', 'line'], rejected: ['Not accepted', 'coral'] };

    const form = $('#subscriptionForm');
    const url = '/api/partners/' + form.dataset.partnerId + '/subscription';
    let plans = {};
    let submitting = false;

    async function load() {
        const response = await fetch(url, { headers: { Accept: 'application/json', 'X-Requested-With': 'XMLHttpRequest' } });
        if (!response.ok) throw new Error('Could not load your subscription. Refresh the page to try again.');
        return response.json();
    }

    function statusCard(state) {
        const card = $('#subscriptionStatus');
        const text = {
            none: ['No subscription yet', 'Choose a plan below. Your listing can go live once it is active.'],
            pending: ['Waiting for activation', 'Gather is checking your request. You will see it here when it is active.'],
            active: [plans[state.current?.plan]?.name + ' is active', 'Your listing can be shown until ' + day(state.endsOn) + '.' + (state.pending ? ' Your renewal is waiting for activation.' : '')],
            expired: ['Your subscription has ended', 'Your listing is hidden, but nothing was deleted. Renew to show it again.'],
            rejected: ['Your request was not accepted', state.last?.reason || 'Check your payment reference and try again.']
        }[state.status];
        const days = state.status === 'active' ? `<div class="sub-days"><b>${state.daysLeft}</b><span class="sm mut">${state.daysLeft === 1 ? 'day' : 'days'} left</span></div>` : '';
        card.innerHTML = `<div><span class="chip sm ${{ active: 'mint', pending: 'but', expired: 'coral', rejected: 'coral' }[state.status] || 'lil'}">${escape(state.status === 'none' ? 'not active' : state.status)}</span><h2 class="mt8">${escape(text[0])}</h2><p class="mut mt8">${escape(text[1])}</p></div>${days}`;
        card.hidden = false;
    }

    function planCards(state) {
        const chosen = $('#planChoices input:checked')?.value || (state.canTry ? 'trial' : 'monthly');
        $('#planChoices').innerHTML = Object.values(plans).map(plan => {
            const blocked = plan.id === 'trial' && !state.canTry;
            return `<label class="plan sub-plan"><input type="radio" name="plan" value="${plan.id}" ${plan.id === chosen && !blocked ? 'checked' : ''} ${blocked ? 'disabled' : ''}>
                <span class="chip sm ${plan.chip}">${escape(plan.tag)}</span><h3>${escape(plan.name)}</h3>
                <div class="sub-price">${money(plan.price)}${plan.price ? `<small> / ${escape(plan.per)}</small>` : ''}</div>
                <p class="mut">${escape(blocked ? 'You have already used your free month.' : plan.note)}</p></label>`;
        }).join('');
        showPayment();
    }

    function showPayment() {
        const plan = plans[$('#planChoices input:checked')?.value];
        if (!plan) return;
        const free = plan.id === 'trial';
        $('#payTitle').textContent = free ? 'Start your free month' : 'Sample payment';
        $('#paymentDetails').hidden = free;
        $('#trialDetails').hidden = !free;
        $('#payAmount').textContent = money(plan.price);
        $('#paymentReference').required = !free;
        $('#subscriptionError').textContent = '';
    }

    function history(state) {
        $('#historyRows').innerHTML = state.history.map(item => {
            const [label, color] = labels[item.shown];
            return `<tr><td><b>${escape(plans[item.plan]?.name || item.plan)}</b></td><td>${money(item.price)}</td><td>${escape(item.reference || '—')}</td>
                <td>${item.startsOn ? day(item.startsOn) + ' – ' + day(item.endsOn) : 'Not started'}</td><td><span class="chip sm ${color}">${label}</span>${item.reason ? `<div class="xs mut mt8">${escape(item.reason)}</div>` : ''}</td></tr>`;
        }).join('');
        $('#subscriptionHistory').hidden = !state.history.length;
    }

    function render({ name, status, state, plans: availablePlans }) {
        plans = availablePlans;
        $('#signInNeeded').hidden = true;
        $('#partnerName').textContent = name;
        statusCard(state);
        form.hidden = Boolean(state.pending) || status === 'suspended';
        planCards(state);
        history(state);
    }

    $('#planChoices').addEventListener('change', showPayment);
    form.addEventListener('submit', async event => {
        event.preventDefault();
        if (submitting) return;
        submitting = true;
        const submit = event.submitter || form.querySelector('[type="submit"]');
        submit.disabled = true;
        try {
            await gatherPost(url, {
                planCode: $('#planChoices input:checked')?.value,
                reference: $('#paymentReference').value
            });
            $('#paymentReference').value = '';
            render(await load());
            scrollTo({ top: 0, behavior: matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth' });
        } catch (error) {
            $('#subscriptionError').textContent = error.message;
        } finally {
            submitting = false;
            submit.disabled = false;
        }
    });

    load().then(render).catch(error => {
        const card = $('#subscriptionStatus');
        $('#signInNeeded').hidden = true;
        card.textContent = error.message;
        card.hidden = false;
    });
})();
