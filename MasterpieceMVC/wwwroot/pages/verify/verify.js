/* Verification demo: code entry, keyboard navigation, paste, and feedback. */
(function initializeVerifyEmailPage() {
    'use strict';

    const verificationForm = document.querySelector('#verifyEmailForm');
    const codeInputs = [...document.querySelectorAll('[data-otp]')];
    const resendButton = document.querySelector('#resendCodeButton');
    const demoVerificationCode = '482915';
    const emailAddress = window.GatherAuth.getEmailAddress();
    let isSubmitting = false;

    document.querySelector('[data-auth-email]').textContent = emailAddress;

    // Browsers can insert an entire SMS/email code into one field through autofill or paste.
    function fillCodeDigits(codeText, startIndex) {
        const digits = codeText.replace(/\D/g, '').slice(0, codeInputs.length - startIndex);
        if (!digits) return;
        for (let offset = 0; offset < digits.length; offset++) {
            codeInputs[startIndex + offset].value = digits[offset];
        }
        const nextIndex = Math.min(startIndex + digits.length, codeInputs.length - 1);
        codeInputs[nextIndex].focus();
        codeInputs[nextIndex].select();
        window.GatherAuth.clearFormError();
    }

    function handleCodeInput(event) {
        const input = event.currentTarget;
        const inputIndex = Number(input.dataset.otp);
        if (input.value.length > 1) {
            fillCodeDigits(input.value, inputIndex);
            return;
        }
        input.value = input.value.replace(/\D/g, '');
        window.GatherAuth.clearFormError();
        if (input.value && inputIndex < codeInputs.length - 1) {
            codeInputs[inputIndex + 1].focus();
            codeInputs[inputIndex + 1].select();
        }
    }

    function handleCodePaste(event) {
        const pastedCode = event.clipboardData.getData('text');
        event.preventDefault();
        fillCodeDigits(pastedCode, Number(event.currentTarget.dataset.otp));
    }

    function handleCodeKeydown(event) {
        const inputIndex = Number(event.currentTarget.dataset.otp);
        let nextIndex = inputIndex;
        if (event.key === 'Backspace' && !event.currentTarget.value) nextIndex = inputIndex - 1;
        if (event.key === 'ArrowLeft') nextIndex = inputIndex - 1;
        if (event.key === 'ArrowRight') nextIndex = inputIndex + 1;
        if (nextIndex === inputIndex || nextIndex < 0 || nextIndex >= codeInputs.length) return;
        event.preventDefault();
        codeInputs[nextIndex].focus();
        codeInputs[nextIndex].select();
    }

    function verifyEmail(event) {
        event.preventDefault();
        if (isSubmitting) return;
        const enteredCode = codeInputs.map(input => input.value).join('');
        if (enteredCode.length !== codeInputs.length) {
            window.GatherAuth.showFormError('Enter all six digits of the verification code.');
            codeInputs.find(input => !input.value).focus();
            return;
        }
        if (enteredCode !== demoVerificationCode) {
            window.GatherAuth.showFormError('For this prototype, use the demo code 482915.');
            codeInputs[0].focus();
            codeInputs[0].select();
            return;
        }
        isSubmitting = true;
        verificationForm.querySelector('[type="submit"]').disabled = true;
        window.GatherAuth.rememberEmailAddress(emailAddress);
        window.GatherPublic.showToast('Verification preview complete — welcome!');
        // This opens the existing prototype dashboard; it does not grant authenticated access.
        setTimeout(function () { window.GatherMotion.navigate(window.GatherAuth.getPageUrl(new URLSearchParams(location.search).get('next') === 'create' ? 'create' : 'dashboard')); }, 700);
    }

    function resendDemoCode() {
        window.GatherAuth.clearFormError();
        window.GatherPublic.showToast('Demo code: 482915. No email is sent in this prototype.');
        codeInputs[0].focus();
        codeInputs[0].select();
    }

    for (const input of codeInputs) {
        input.addEventListener('input', handleCodeInput);
        input.addEventListener('paste', handleCodePaste);
        input.addEventListener('keydown', handleCodeKeydown);
        input.addEventListener('focus', function () { input.select(); });
    }
    verificationForm.addEventListener('submit', verifyEmail);
    resendButton.addEventListener('click', resendDemoCode);
})();
