/* Forgot password demo: validate an email and open its reset preview. */
(function initializeForgotPasswordPage() {
    'use strict';

    const resetRequestForm = document.querySelector('#forgotPasswordForm');
    const emailInput = document.querySelector('#resetEmail');
    const submitButton = resetRequestForm.querySelector('[type="submit"]');
    let isSubmitting = false;

    emailInput.value = window.GatherAuth.getEmailAddress();

    function requestResetPreview(event) {
        event.preventDefault();
        if (isSubmitting) return;
        emailInput.value = emailInput.value.trim();
        if (!resetRequestForm.reportValidity()) return;
        const emailAddress = emailInput.value;
        window.GatherAuth.rememberEmailAddress(emailAddress);
        window.GatherAuth.clearFormError();
        isSubmitting = true;
        submitButton.disabled = true;
        window.GatherPublic.showToast('Opening the reset preview. No email is sent.');
        setTimeout(function () { window.GatherMotion.navigate(window.GatherAuth.getPageUrl('reset', emailAddress)); }, 700);
    }

    emailInput.addEventListener('input', window.GatherAuth.clearFormError);
    resetRequestForm.addEventListener('submit', requestResetPreview);
})();
