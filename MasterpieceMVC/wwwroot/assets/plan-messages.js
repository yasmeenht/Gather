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

    function close() {
        document.querySelector('.dashboardNotificationsPanel')?.remove();
        bells().forEach(bell => bell.setAttribute('aria-expanded', 'false'));
    }

    async function toggle(bell) {
        if (document.querySelector('.dashboardNotificationsPanel')) { close(); return; }
        const panel = document.createElement('section');
        panel.className = 'dashboardNotificationsPanel';
        panel.setAttribute('aria-label', 'Notifications');
        panel.innerHTML = '<div class="row sp"><h3>Notifications</h3><button class="chip" type="button" aria-label="Close notifications">×</button></div>' +
            '<div data-bell-list>Loading notifications…</div>';
        panel.querySelector('button').addEventListener('click', () => { close(); bell.focus(); });
        bell.setAttribute('aria-expanded', 'true');
        document.body.append(panel);
        const list = panel.querySelector('[data-bell-list]');
        try { list.innerHTML = await loadList(); }
        catch { list.textContent = 'Couldn’t load this information. Please try again.'; }
    }

    async function readAll(button) {
        button.disabled = true;
        try {
            await markRead();
            unread = 0;
            paintBell();
            close();
            bells()[0]?.focus();
        } catch (error) {
            button.disabled = false;
            button.insertAdjacentHTML('afterend', '<p role="alert"></p>');
            button.nextElementSibling.textContent = error.message;
        }
    }

    document.addEventListener('click', async event => {
        const bell = event.target.closest('.bell,.dashboardNotifications');
        // On the rooms page the bell opens a dialog (page-dialog.js).
        if (bell && !bell.dataset.dialog) { event.preventDefault(); toggle(bell); return; }

        const all = event.target.closest('[data-read-all]');
        if (all) { readAll(all); return; }

        const link = event.target.closest('a[data-read]:not([data-read=""])');
        if (!link || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
        event.preventDefault();
        try { await markRead(link.dataset.read); } catch { /* The page still opens. */ }
        location.assign(link.href);
    });

    paintBell();
    // Coming back to this tab: the number may have changed.
    window.addEventListener('focus', () => { if (bells().length) loadList().catch(() => {}); });
    // Pages that still draw their top bar with JavaScript.
    const navbar = document.querySelector('#dashboardNavbar');
    if (navbar) new MutationObserver(paintBell).observe(navbar, { childList: true });
})();
