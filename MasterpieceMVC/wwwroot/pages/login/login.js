/* Log in: browser checks, then the form goes to the server and the pass waits for its answer. */
(function initializeLogin() {
    'use strict';
    const form = document.querySelector('#loginForm');
    const password = document.querySelector('#loginPassword');
    let sending = false;
    form.addEventListener('submit', async function (event) {
        event.preventDefault();
        if (sending || !form.reportValidity()) return;
        sending = true;
        if (await window.GatherAuth.enter(form)) return;
        sending = false;
        password.value = '';
        password.focus();
        window.GatherAuth.drawPass();
    });
})();
