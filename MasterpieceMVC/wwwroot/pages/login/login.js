/* Browser-local sign-in for the existing Gather prototype. */
(function initializeLogin() {
    'use strict';
    const form = document.querySelector('#loginForm');
    const emailInput = document.querySelector('#loginEmail');
    form.addEventListener('submit', function (event) {
        event.preventDefault();
        if (!form.reportValidity()) return;
        const next = new URLSearchParams(location.search).get('next');
        const destination = next === 'create' ? '../create/create.html' : '../dashboard/dashboard.html';
        window.GatherMotion.navigate(new URL(destination, location.href).href);
    });
})();
