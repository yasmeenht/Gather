/* Shared public navigation and the original reveal/parallax behavior. */
(function initializeGatherPublicPage() {
    'use strict';

    const projectRoot = new URL('../../', document.currentScript.src);
    let revealObserver;

    // Public pages use ordinary links; only the two homepage sections need scroll handling.
    function getPageUrl(pageName) {
        const routes = {
            home: 'pages/home/home.html', how: 'pages/how/how.html', features: 'pages/features/features.html', town: 'pages/town/town.html',
            pricing: 'pages/subscription/subscription.html?public=1',
            subscription: 'pages/subscription/subscription.html',
            dashboard: 'pages/dashboard/dashboard.html', create: 'pages/create/create.html',
            register: 'pages/register/register.html', login: 'pages/login/login.html',
            verify: 'pages/verify/verify.html', forgot: 'pages/forgot/forgot.html', reset: 'pages/reset/reset.html',
            admin: 'pages/admin/dashboard/dashboard.html', partners: 'pages/partners/login.html', '404': 'pages/404/404.html'
        };
        if (pageName === 'create') {
            const createUrl = new URL(routes.create, projectRoot);
            return createUrl.href;
            const loginUrl = new URL(routes.login, projectRoot);
            loginUrl.searchParams.set('next', 'create');
            return loginUrl.href;
        }
        return new URL(routes[pageName] || routes['404'], projectRoot).href;
    }

    function connectPageLinks(root = document) {
        for (const link of root.querySelectorAll('a[href^="#/"]')) {
            const route = link.getAttribute('href').replace(/^#\/?/, '').split('/')[0] || 'home';
            if (route === 'create' || (route === 'register' && !link.hasAttribute('data-account-register'))) link.dataset.startGather = 'true';
            link.href = getPageUrl(link.dataset.startGather ? 'create' : route);
            if (link.dataset.scroll) {
                link.href = getPageUrl('home') + '#' + link.dataset.scroll;
            }
        }
    }

    function scrollToSection(sectionName, behavior = 'smooth') {
        const section = document.getElementById(sectionName);
        if (!section) return;
        const sectionTop = section.getBoundingClientRect().top + window.scrollY - 70;
        window.scrollTo({ top: sectionTop, behavior });
    }

    function handlePublicNavigation(event) {
        const startLink = event.target.closest('a[data-start-gather]');
        if (startLink) startLink.href = getPageUrl('create');
        const sectionLink = event.target.closest('[data-scroll]');
        if (sectionLink && document.getElementById(sectionLink.dataset.scroll)) {
            event.preventDefault();
            history.replaceState(null, '', '#' + sectionLink.dataset.scroll);
            scrollToSection(sectionLink.dataset.scroll);
            return;
        }
        const routeControl = event.target.closest('[data-go]');
        if (!routeControl) return;
        event.preventDefault();
        const pageName = routeControl.dataset.go.split('/')[0];
        window.GatherMotion.navigate(getPageUrl(pageName));
    }

    function animateCounter(element) {
        const targetNumber = Number.parseFloat(element.dataset.count);
        const duration = Number(element.dataset.dur) || 1500;
        const suffix = element.dataset.suffix || '';
        const decimalPlaces = Number(element.dataset.dec) || 0;
        const startedAt = performance.now();
        requestAnimationFrame(updateCounter);

        function updateCounter(now) {
            const progress = Math.max(0, Math.min(1, (now - startedAt) / duration));
            const easedProgress = 1 - Math.pow(1 - progress, 3);
            element.textContent = (targetNumber * easedProgress).toFixed(decimalPlaces) + suffix;
            if (progress < 1) requestAnimationFrame(updateCounter);
        }
    }

    function revealElement(element) {
        if (element.classList.contains('rv') || element.classList.contains('draw')) {
            element.classList.add('vis');
        }
        if (element.dataset.count !== undefined && !element.dataset.counted) {
            // A replaced feature panel gets new elements; each counter should run only once.
            element.dataset.counted = 'true';
            setTimeout(function () { animateCounter(element); }, Number(element.dataset.delay) || 0);
        }
        if (element.dataset.w !== undefined) {
            setTimeout(function () { element.style.width = element.dataset.w + '%'; }, Number(element.dataset.delay) || 80);
        }
        if (element.dataset.h !== undefined) {
            setTimeout(function () { element.style.height = element.dataset.h + '%'; }, Number(element.dataset.delay) || 80);
        }
        if (element.dataset.p !== undefined) element.style.setProperty('--p', element.dataset.p);
    }

    function initializeImages(root = document) {
        for (const image of root.querySelectorAll('.ph img')) {
            image.onload = function () { image.classList.add('ok'); image.hidden = false; };
            image.onerror = function () {
                // Keep the existing illustration visible when a remote photograph is unavailable.
                image.hidden = true;
                image.classList.remove('ok');
            };
            if (image.complete) {
                if (image.naturalWidth) image.onload();
                else image.onerror();
            }
        }
    }

    function observeReveals(root = document) {
        initializeImages(root);
        if (!revealObserver) {
            // Observe visibility instead of repeatedly checking every element on scroll.
            revealObserver = new IntersectionObserver(function (entries) {
                for (const entry of entries) {
                    if (!entry.isIntersecting) continue;
                    revealElement(entry.target);
                    revealObserver.unobserve(entry.target);
                }
            }, { threshold: 0, rootMargin: '0px' });
        }
        for (const element of root.querySelectorAll('.rv,.draw,[data-count],[data-w],[data-h],[data-p]')) {
            revealObserver.observe(element);
        }
    }

    function updateParallaxOnPointer(event) {
        const container = event.currentTarget;
        const bounds = container.getBoundingClientRect();
        container.style.setProperty('--mx', ((event.clientX - bounds.left) / bounds.width - 0.5) * 2);
        container.style.setProperty('--my', ((event.clientY - bounds.top) / bounds.height - 0.5) * 2);
    }

    function updateParallaxOnScroll() {
        for (const container of document.querySelectorAll('.pxc')) {
            const bounds = container.getBoundingClientRect();
            if (bounds.bottom < -200 || bounds.top > innerHeight + 200) continue;
            container.style.setProperty('--sy', (-bounds.top / 10).toFixed(1));
        }
    }

    function initializeParallax() {
        for (const element of document.querySelectorAll('[data-d]')) {
            const depth = Number(element.dataset.d);
            element.style.setProperty('--d', depth);
            let direction = 1;
            if (depth < 0) direction = -1;
            element.style.setProperty('--s', Number((Math.abs(depth) / 40).toFixed(2)) * direction);
        }
        for (const container of document.querySelectorAll('.pxc')) {
            container.addEventListener('mousemove', updateParallaxOnPointer);
        }
        window.addEventListener('scroll', updateParallaxOnScroll, { passive: true });
        updateParallaxOnScroll();
    }

    function showConfetti(pieceCount = 110) {
        const colors = ['#3347FF', '#8CE7C0', '#FFE17A', '#C9C2FF', '#FF6A4D', '#fff'];
        for (let index = 0; index < pieceCount; index++) {
            const piece = document.createElement('i');
            piece.className = 'cf';
            piece.style.left = Math.random() * 100 + 'vw';
            piece.style.background = colors[index % colors.length];
            piece.style.setProperty('--x', (Math.random() * 200 - 100) + 'px');
            piece.style.animationDuration = (2 + Math.random() * 2) + 's';
            piece.style.animationDelay = Math.random() * 0.6 + 's';
            piece.style.width = (6 + Math.random() * 8) + 'px';
            piece.style.height = (8 + Math.random() * 12) + 'px';
            document.body.append(piece);
            setTimeout(function () { piece.remove(); }, 5200);
        }
    }

    function showToast(message) {
        const previousToast = document.querySelector('.toast');
        if (previousToast) previousToast.remove();
        const toast = document.createElement('div');
        toast.className = 'toast';
        toast.setAttribute('role', 'status');
        toast.textContent = message;
        document.body.append(toast);
        setTimeout(function () { toast.remove(); }, 3000);
    }

    function handleScreenDirectoryClick(event) {
        const directory = document.querySelector('.drawer');
        if (!directory) return;
        const panel = directory.querySelector('.dock-panel');
        const button = directory.querySelector('.dock-btn');
        if (event.target.closest('.dock-btn')) {
            panel.hidden = !panel.hidden;
            button.setAttribute('aria-expanded', String(!panel.hidden));
        } else if (!directory.contains(event.target)) {
            panel.hidden = true;
            button.setAttribute('aria-expanded', 'false');
        }
    }

    function handleDirectoryKeyboard(event) {
        if (event.key !== 'Escape') return;
        const panel = document.querySelector('.drawer .dock-panel');
        if (!panel || panel.hidden) return;
        panel.hidden = true;
        const button = document.querySelector('.dock-btn');
        button.setAttribute('aria-expanded', 'false');
        button.focus();
    }

    // A small shared API avoids duplicating navigation and motion across public pages.
    window.GatherPublic = { connectPageLinks, observeReveals, scrollToSection, showConfetti, showToast };
    connectPageLinks();
    observeReveals();
    initializeParallax();
    document.addEventListener('click', handlePublicNavigation);
    document.addEventListener('click', handleScreenDirectoryClick);
    document.addEventListener('keydown', handleDirectoryKeyboard);
    window.addEventListener('pagehide', function () { if (revealObserver) revealObserver.disconnect(); });
    // A back/forward cache restore reuses this document and needs its observers reconnected.
    window.addEventListener('pageshow', function () {
        observeReveals();
        for (const link of document.querySelectorAll('a[data-start-gather]')) link.href = getPageUrl('create');
    });
    if (location.hash.startsWith('#/')) {
        const routeName = location.hash.slice(2).split('/')[0];
        if (routeName) location.replace(getPageUrl(routeName));
    }
})();
