/* Shared helpers for the sign-in pages: form errors and the server's one-time notices. */
(function initializeGatherAuthentication() {
    'use strict';

    function showFormError(message) {
        const errorMessage = document.querySelector('#authFormError');
        errorMessage.textContent = message;
        errorMessage.hidden = !message;
    }

    function clearFormError() {
        showFormError('');
    }

    // A one-time notice from the server (for example "a new code is on its way") shows as the usual toast.
    const notice = document.querySelector('[data-auth-notice]');
    if (notice && notice.dataset.authNotice && window.GatherPublic) window.GatherPublic.showToast(notice.dataset.authNotice);

    // These are small shared browser utilities, not an authentication/session system.
    window.GatherAuth = { showFormError, clearFormError };
})();
