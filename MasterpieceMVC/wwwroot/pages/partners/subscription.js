/* Partner subscription page: shows the payment details that belong to the chosen plan. */
(() => {
    'use strict';
    const form = document.querySelector('#subscriptionForm');
    if (!form) return;
    const find = selector => form.querySelector(selector);

    find('#planChoices').addEventListener('change', event => {
        const free = event.target.value === 'trial';
        find('#payTitle').textContent = free ? 'Start your free month' : 'Sample payment';
        find('#paymentDetails').hidden = free;
        find('#trialDetails').hidden = !free;
        find('#payAmount').textContent = event.target.dataset.price;
        find('#paymentReference').required = !free;
        find('#subscriptionError').textContent = '';
    });
})();
