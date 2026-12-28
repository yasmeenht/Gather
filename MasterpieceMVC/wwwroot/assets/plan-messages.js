/* The bell in the top bar. The server draws the list (NotificationsController); this file opens and closes it.
   The number of unread notifications comes with every page, in <meta name="gather-user" data-unread>. */
(() => {
    'use strict';
    const user = document.querySelector('meta[name="gather-user"]');
    if (!user) return;
    let unread = Number(user.dataset.unread);
    const bells = () => document.querySelectorAll('.bell,.dashboardNotifications');

    function paintBell() {
        for (const bell of bells()) {
            bell.setAttribute('aria-label', unread ? `Notifications · ${unread} unread` : 'Notifications');
            bell.querySelector('.notificationDot,s')?.toggleAttribute('hidden', !unread);
        }
    }

    async function loadList() {
        const response = await fetch('/Notifications', { headers: { 'X-Requested-With': 'XMLHttpRequest' } });
        if (!response.ok) throw Error();
        const html = await response.text();
        unread = Number(/data-unread="(\d+)"/.exec(html)[1]);
        paintBell();
        return html;
    }

    async function markRead(id = '') {
        const token = document.querySelector('meta[name="gather-antiforgery"]');
        const response = await fetch('/Notifications/Read/' + id, { method: 'POST', headers: { [token.dataset.header]: token.content, 'X-Requested-With': 'XMLHttpRequest' } });
        if (response.status === 401) location.assign('/Account/Login?returnUrl=' + encodeURIComponent(location.pathname + location.search));
        if (!response.ok) throw new Error('That didn’t go through. Please try again.');
    }

    const openPanel = () => document.querySelector('.noticePanel:not(.closing)');

    function close() {
        document.querySelector('.noticeShade')?.remove();
        const panel = openPanel();
        panel?.classList.add('closing');
        setTimeout(() => panel?.remove(), 150);
        bells().forEach(bell => bell.setAttribute('aria-expanded', 'false'));
    }

    async function toggle(bell) {
        if (openPanel()) { close(); return; }
        const panel = document.createElement('section');
        panel.className = 'noticePanel';
        panel.tabIndex = -1;
        panel.setAttribute('aria-label', 'Notifications');
        panel.innerHTML = '<div class="noticeHead"><h3>Notifications</h3><button type="button" data-read-all hidden>Mark all as read</button>' +
            '<button type="button" data-close-notices aria-label="Close notifications"><svg class="ic" viewBox="0 0 24 24" aria-hidden="true"><path d="M6 6l12 12M18 6L6 18"/></svg></button></div>' +
            '<p class="noticeError" role="alert" hidden></p><div class="noticeBody" data-bell-list><p>Loading notifications…</p></div>';
        panel.querySelector('[data-close-notices]').addEventListener('click', () => { close(); bell.focus(); });
        bell.setAttribute('aria-expanded', 'true');
        const shade = document.createElement('div');
        shade.className = 'noticeShade';
        document.body.append(shade, panel);
        panel.focus({ preventScroll: true });
        const list = panel.querySelector('[data-bell-list]');
        try {
            list.innerHTML = await loadList();
            panel.querySelector('[data-read-all]').hidden = !unread;
        } catch { list.innerHTML = '<p>Couldn’t load this information. Please try again.</p>'; }
    }

    async function readAll(button) {
        button.disabled = true;
        try {
            await markRead();
            unread = 0;
            paintBell();
            // The list stays open, now without the unread marks.
            const panel = button.closest('.noticePanel');
            panel.querySelectorAll('.notice.unread').forEach(row => { row.classList.remove('unread'); delete row.dataset.read; });
            panel.querySelectorAll('.noticeDot').forEach(dot => dot.remove());
            button.hidden = true;
            panel.focus({ preventScroll: true });
        } catch (error) {
            button.disabled = false;
            const problem = document.querySelector('.noticeError');
            problem.textContent = error.message;
            problem.hidden = false;
        }
    }

    document.addEventListener('click', async event => {
        const bell = event.target.closest('.bell,.dashboardNotifications');
        if (bell) { event.preventDefault(); toggle(bell); return; }
        if (openPanel() && !event.target.closest('.noticePanel')) close();

        const all = event.target.closest('[data-read-all]');
        if (all) { readAll(all); return; }

        const link = event.target.closest('a[data-read]:not([data-read=""])');
        if (!link || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
        event.preventDefault();
        try { await markRead(link.dataset.read); } catch { /* The page still opens. */ }
        location.assign(link.href);
    });

    document.addEventListener('keydown', event => {
        if (event.key !== 'Escape' || !openPanel()) return;
        close();
        bells()[0]?.focus();
    });

    paintBell();
    // Coming back to this tab: the number may have changed.
    window.addEventListener('focus', () => { if (bells().length) loadList().catch(() => {}); });
    // Pages that still draw their top bar with JavaScript.
    const navbar = document.querySelector('#dashboardNavbar');
    if (navbar) new MutationObserver(paintBell).observe(navbar, { childList: true });
})();
