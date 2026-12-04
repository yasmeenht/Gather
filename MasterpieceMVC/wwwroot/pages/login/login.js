/* Log in: browser checks before the form posts to the server. */
(function initializeLogin() {
    'use strict';
    const form = document.querySelector('#loginForm');
    form.addEventListener('submit', function (event) {
        // Block only an invalid form; a valid one is sent to the server.
        if (!form.reportValidity()) event.preventDefault();
    });
})();
