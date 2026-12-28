/* Verification: code entry, keyboard navigation and paste. The server checks the code. */
(function initializeVerifyEmailPage() {
    'use strict';

    const verificationForm = document.querySelector('#verifyEmailForm');
    const codeInputs = [...document.querySelectorAll('[data-otp]')];
    let isSubmitting = false;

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
        window.GatherAuth.drawPass();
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

    async function verifyEmail(event) {
        event.preventDefault();
        if (isSubmitting) return;
        const enteredCode = codeInputs.map(input => input.value).join('');
        if (enteredCode.length !== codeInputs.length) {
            window.GatherAuth.showFormError('Enter all six digits of the verification code.');
            codeInputs.find(input => !input.value).focus();
            return;
        }
        isSubmitting = true;
        // The code confirms the account and signs in, so the pass tears here as well.
        if (await window.GatherAuth.enter(verificationForm)) return;
        isSubmitting = false;
        for (const input of codeInputs) input.value = '';
        document.querySelector('#verifyPassword').value = '';
        codeInputs[0].focus();
        window.GatherAuth.drawPass();
    }

    for (const input of codeInputs) {
        input.addEventListener('input', handleCodeInput);
        input.addEventListener('paste', handleCodePaste);
        input.addEventListener('keydown', handleCodeKeydown);
        input.addEventListener('focus', function () { input.select(); });
    }
    verificationForm.addEventListener('submit', verifyEmail);
})();
