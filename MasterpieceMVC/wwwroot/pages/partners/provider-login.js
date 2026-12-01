/* Fictional accounts let reviewers follow a public listing into its owner's workspace. */
(() => {
    'use strict';
    const store = window.GatherProviders;
    const select = document.querySelector('#sampleProvider');
    const email = document.querySelector('#providerEmail');
    const labels = { restaurant: 'Restaurants', activity: 'Activities', guide: 'Tour guides', events: 'Event organizers' };
    for (const [type, label] of Object.entries(labels)) {
        const group = document.createElement('optgroup'); group.label = label;
        for (const provider of store.samples.filter(provider => provider.type === type && !provider.destination)) {
            const option = document.createElement('option');
            option.value = provider.id; option.textContent = provider.name; group.append(option);
        }
        select.append(group);
    }
    function chooseSample() {
        email.value = store.getProvider(select.value).email;
        document.querySelector('#providerLoginError').textContent = '';
    }
    select.addEventListener('change', chooseSample);
    chooseSample();
    document.querySelector('#providerLoginForm').addEventListener('submit', event => {
        event.preventDefault();
        if (!event.target.reportValidity()) return;
        if (!store.signIn(email.value, document.querySelector('#providerPassword').value)) {
            document.querySelector('#providerLoginError').textContent = 'Use one of the sample provider emails and the demo password shown above.';
            return;
        }
        location.href = 'partners.html';
    });
})();
