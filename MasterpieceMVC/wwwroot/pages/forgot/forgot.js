/* Forgot password: browser checks before the form posts to the server. */
(function initializeForgotPasswordPage() {
    'use strict';

    const resetRequestForm = document.querySelector('#forgotPasswordForm');
    const emailInput = document.querySelector('#resetEmail');
    const submitButton = resetRequestForm.querySelector('[type="submit"]');
    let isSubmitting = false;

    function requestResetLink(event) {
        if (isSubmitting) { event.preventDefault(); return; }
        emailInput.value = emailInput.value.trim();
        if (!resetRequestForm.reportValidity()) { event.preventDefault(); return; }
        window.GatherAuth.clearFormError();
        isSubmitting = true;
        submitButton.disabled = true;
    }

    emailInput.addEventListener('input', window.GatherAuth.clearFormError);
    resetRequestForm.addEventListener('submit', requestResetLink);
})();
