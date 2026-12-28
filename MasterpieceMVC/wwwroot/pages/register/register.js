/* Register: first the kind of account, then the form of a personal account. */
(function initializeRegistration() {
    'use strict';
    const form = document.querySelector('#registerForm');
    if (!form) return;
    const password = document.querySelector('#rpw');
    const confirmation = document.querySelector('#rpw2');
    function checkPasswords() {
        confirmation.setCustomValidity(confirmation.value && confirmation.value !== password.value ? 'Passwords do not match.' : '');
        window.GatherAuth.clearFormError();
    }
    password.addEventListener('input', checkPasswords);
    confirmation.addEventListener('input', checkPasswords);
    form.addEventListener('submit', function (event) {
        checkPasswords();
        if (!form.reportValidity()) event.preventDefault();
    });

    // The chosen pass grows into the form. The addresses are real, so Back, a new tab and no JavaScript work too.
    const choice = document.querySelector('#choice');
    const pass = document.querySelector('#pass');
    const personal = document.querySelector('#choosePersonal');
    const change = document.querySelector('#changeType');
    const choosing = () => new URL(location.href).searchParams.get('type') !== 'personal';

    async function draw() {
        const root = document.documentElement;
        const swap = () => {
            choice.hidden = !choosing();
            pass.hidden = choosing();
            root.classList.toggle('choosing', choosing());
            scrollTo(0, 0);
        };
        root.classList.toggle('choosing', !choice.hidden);
        if (document.startViewTransition && !matchMedia('(prefers-reduced-motion: reduce)').matches) await document.startViewTransition(swap).updateCallbackDone;
        else swap();
        document.querySelector(choosing() ? '#choiceHeading' : '#registerName').focus({ preventScroll: true });
    }
    function open(event) {
        if (event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
        event.preventDefault();
        history.pushState(null, '', event.currentTarget.href);
        draw();
    }
    personal.addEventListener('click', open);
    change.addEventListener('click', open);
    addEventListener('popstate', draw);
})();
