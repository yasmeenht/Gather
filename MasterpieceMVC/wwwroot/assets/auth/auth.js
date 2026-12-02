/* Shared email context and feedback for the three authentication prototypes. */
(function initializeGatherAuthentication() {
    'use strict';

    const projectRoot = new URL('../../', document.currentScript.src);
    const emailStorageKey = 'gather.auth.email.v1';

    // Only an email address is remembered. Passwords and verification codes are never saved.
    function getEmailAddress() {
        const requestedEmail = new URLSearchParams(location.search).get('email');
        if (requestedEmail && isEmailAddress(requestedEmail)) return requestedEmail.trim();
        return 'lina@example.com';
    }

    function isEmailAddress(emailAddress) {
        const emailInput = document.createElement('input');
        emailInput.type = 'email';
        emailInput.value = emailAddress.trim();
        return Boolean(emailInput.value) && emailInput.checkValidity();
    }

    function rememberEmailAddress(emailAddress) { /* Email is passed through the existing preview links. */ }

    function getPageUrl(pageName, emailAddress) {
        const pagePaths = {
            login: 'pages/login/login.html',
            register: 'pages/register/register.html',
            create: 'pages/create/create.html',
            verify: 'pages/verify/verify.html',
            forgot: 'pages/forgot/forgot.html',
            reset: 'pages/reset/reset.html',
            dashboard: 'pages/dashboard/dashboard.html',
            home: 'pages/home/home.html'
        };
        const pageUrl = new URL(pagePaths[pageName] || pagePaths.home, projectRoot);
        if (new URLSearchParams(location.search).get('next') === 'create') pageUrl.searchParams.set('next', 'create');
        if (emailAddress) pageUrl.searchParams.set('email', emailAddress);
        return pageUrl.href;
    }

    function showFormError(message) {
        const errorMessage = document.querySelector('#authFormError');
        errorMessage.textContent = message;
        errorMessage.hidden = !message;
    }

    function clearFormError() {
        showFormError('');
    }

    // Carry the requested destination across login, registration and verification.
    if (new URLSearchParams(location.search).get('next') === 'create') {
        for (const link of document.querySelectorAll('.auth a')) {
            if (!/\/pages\/(login|register)\//.test(link.href)) continue;
            const target = new URL(link.href);
            target.searchParams.set('next', 'create');
            link.href = target.href;
        }
    }

    // A one-time notice from the server (for example "a new code is on its way") shows as the usual toast.
    const notice = document.querySelector('[data-auth-notice]');
    if (notice && notice.dataset.authNotice && window.GatherPublic) window.GatherPublic.showToast(notice.dataset.authNotice);

    // These are small shared browser utilities, not an authentication/session system.
    window.GatherAuth = { getEmailAddress, rememberEmailAddress, getPageUrl, showFormError, clearFormError };
})();
