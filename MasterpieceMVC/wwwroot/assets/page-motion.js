/* Gather's original three-bar wipe, shared across the standalone prototype pages. */
(function initializeGatherMotion() {
    'use strict';
    if (window.GatherMotion) return;
    const reducedMotion = matchMedia('(prefers-reduced-motion: reduce)');
    const adminPage = document.body?.hasAttribute('data-admin-page');
    let leaving = false;
    let wipe;

    function createWipe() {
        if (wipe) return wipe;
        wipe = document.createElement('div');
        wipe.id = 'gather-page-wipe';
        wipe.className = 'wipe reset';
        wipe.setAttribute('aria-hidden','true');
        wipe.innerHTML = '<i></i><i></i><i></i>';
        document.body.append(wipe);
        return wipe;
    }

    function confetti(count = 70) {
        if (reducedMotion.matches) return;
        const colors = ['#3347FF','#8CE7C0','#FFE17A','#C9C2FF','#FF6A4D','#fff'];
        for (let index = 0; index < count; index++) {
            const piece = document.createElement('i');
            piece.className = 'gather-confetti';
            piece.style.left = Math.random() * 100 + 'vw';
            piece.style.background = colors[index % colors.length];
            piece.style.setProperty('--x',Math.random() * 200 - 100 + 'px');
            piece.style.animationDuration = 2 + Math.random() * 2 + 's';
            piece.style.animationDelay = Math.random() * .6 + 's';
            piece.style.width = 6 + Math.random() * 8 + 'px';
            piece.style.height = 8 + Math.random() * 12 + 'px';
            document.body.append(piece);
            setTimeout(() => piece.remove(),5200);
        }
    }

    function navigate(destination) {
        const url = new URL(destination,location.href);
        if (leaving) return;
        if (url.origin !== location.origin || adminPage || reducedMotion.matches) {
            location.assign(url.href);
            return;
        }
        leaving = true;
        const overlay = createWipe();
        overlay.className = 'wipe reset';
        void overlay.offsetWidth;
        overlay.className = 'wipe go';
        // Match the reference: change screens after 440 ms, then uncover the new page.
        setTimeout(() => location.assign(url.href),440);
    }

    // A real form POST leaves the page behind the same wipe as a link does.
    function submit(form) {
        if (leaving) return;
        if (adminPage || reducedMotion.matches) {
            form.submit();
            return;
        }
        leaving = true;
        const overlay = createWipe();
        overlay.className = 'wipe reset';
        void overlay.offsetWidth;
        overlay.className = 'wipe go';
        setTimeout(() => form.submit(),440);
    }

    // In-page steps use the same three strips without reloading the form or its draft.
    async function transition(changeScreen) {
        if (leaving) return false;
        if (adminPage || reducedMotion.matches) {
            changeScreen();
            return true;
        }
        leaving = true;
        const overlay = createWipe();
        overlay.className = 'wipe reset';
        void overlay.offsetWidth;
        overlay.className = 'wipe go';
        await new Promise(resolve => setTimeout(resolve,440));
        try {
            changeScreen();
        } finally {
            revealArrival();
            // Let all three strips clear before another step can start.
            await new Promise(resolve => setTimeout(resolve,700));
        }
        return true;
    }

    function revealArrival() {
        leaving = false;
        const overlay = createWipe();
        if (reducedMotion.matches) { overlay.className = 'wipe'; return; }
        overlay.className = 'wipe reset go';
        void overlay.offsetWidth;
        requestAnimationFrame(() => requestAnimationFrame(() => {
            overlay.className = 'wipe out';
            setTimeout(() => { if (!leaving) overlay.className = 'wipe'; },620);
        }));
    }

    document.addEventListener('click',event => {
        if (adminPage) return;
        if (event.target.closest('[data-provider-open],[data-provider-request],[data-provider-withdraw],[data-provider-plan]')) return;
        if (event.defaultPrevented || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
        const link = event.target.closest('a[href]');
        if (!link || link.hasAttribute('download') || (link.target && link.target !== '_self')) return;
        const url = new URL(link.href,location.href);
        if (url.origin !== location.origin || !['http:','https:'].includes(url.protocol)) return;
        // In-page anchors and the preference step animations keep their own behavior.
        if (url.pathname === location.pathname && url.search === location.search) return;
        event.preventDefault();
        navigate(url.href);
    });
    window.GatherMotion = {navigate,submit,transition,confetti};
    if (!adminPage) {
        revealArrival();
        window.addEventListener('pageshow',event => { if (event.persisted) revealArrival(); });
    }
})();
