/* Reset password: browser checks before the form posts to the server. */
(function initializeResetPasswordPage() {
    'use strict';

    const passwordForm = document.querySelector('#resetPasswordForm');
    const successHeading = document.querySelector('#resetSuccessHeading');
    if (successHeading) {
        successHeading.focus();
        window.GatherPublic.showToast('Password updated.');
    }
    if (!passwordForm) return;

    const newPasswordInput = document.querySelector('#newPassword');
    const confirmPasswordInput = document.querySelector('#confirmPassword');
    let isSubmitting = false;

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

    function submitNewPassword(event) {
        if (isSubmitting || !validatePasswords()) { event.preventDefault(); return; }
        isSubmitting = true;
    }

    newPasswordInput.addEventListener('input', clearPasswordError);
    confirmPasswordInput.addEventListener('input', clearPasswordError);
    passwordForm.addEventListener('submit', submitNewPassword);
})();
