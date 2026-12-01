/* Reset password demo: validate matching fields without saving a password. */
(function initializeResetPasswordPage() {
    'use strict';

    const passwordForm = document.querySelector('#resetPasswordForm');
    const newPasswordInput = document.querySelector('#newPassword');
    const confirmPasswordInput = document.querySelector('#confirmPassword');
    const successTemplate = document.querySelector('#resetSuccessTemplate');
    let isSubmitting = false;

    document.querySelector('[data-auth-email]').textContent = window.GatherAuth.getEmailAddress();

    function clearPasswordError() {
        confirmPasswordInput.setCustomValidity('');
        window.GatherAuth.clearFormError();
    }

    function validatePasswords() {
        clearPasswordError();
        if (!passwordForm.reportValidity()) return false;
        if (newPasswordInput.value !== confirmPasswordInput.value) {
            const message = 'Your passwords do not match. Enter the same password in both fields.';
            confirmPasswordInput.setCustomValidity(message);
            window.GatherAuth.showFormError(message);
            confirmPasswordInput.focus();
            return false;
        }
        return true;
    }

    function showResetSuccess() {
        // Keep credentials out of storage, URLs, and console output, even in a prototype.
        newPasswordInput.value = '';
        confirmPasswordInput.value = '';
        const successContent = successTemplate.content.cloneNode(true);
        passwordForm.replaceWith(successContent);
        window.GatherAuth.clearFormError();
        window.GatherPublic.connectPageLinks(document.querySelector('.auth .box'));
        document.querySelector('#resetSuccessHeading').focus();
        window.GatherPublic.showToast('Password reset preview complete. No password was stored.');
    }

    function previewPasswordReset(event) {
        event.preventDefault();
        if (isSubmitting || !validatePasswords()) return;
        isSubmitting = true;
        showResetSuccess();
    }

    newPasswordInput.addEventListener('input', clearPasswordError);
    confirmPasswordInput.addEventListener('input', clearPasswordError);
    passwordForm.addEventListener('submit', previewPasswordReset);
})();
