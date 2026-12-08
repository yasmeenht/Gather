/* File navigation replaces prototype hash links on these standalone pages. */
const adminPageName = document.body.dataset.adminPage;
const adminRootURL = new URL('../', document.currentScript.src);
const projectPagesURL = new URL('../../', document.currentScript.src);
const adminPageNames = { '': 'dashboard', stats: 'statistics', users: 'users', rooms: 'rooms', places: 'places', reports: 'reports', partners: 'partners', settings: 'settings' };
function adminPageURL(name) {
    return new URL(name + '/' + name + '.html', adminRootURL).href;
}
function prototypeRouteURL(route) {
    if (route === 'admin' || route.startsWith('admin/')) {
        const section = route.split('/')[1] || '';
        return adminPageURL(adminPageNames[section] || 'dashboard');
    }
    if (route === 'login') return new URL('login/login.html', projectPagesURL).href;
    if (route.startsWith('gallery')) return adminPageURL('gallery-demo');
    const name = route.split('/')[0] || 'home';
    return new URL(name + '/' + name + '.html', projectPagesURL).href;
}
const originalFileParse = parse;
parse = function () {
    if (adminPageName === 'demo') return { name: 'login', args: [] };
    if (adminPageName === 'gallery-demo') return { name: 'gallery', args: ['a2'] };
    const tab = adminPageName === 'dashboard' ? '' : adminPageName === 'statistics' ? 'stats' : adminPageName;
    return { name: 'admin', args: [tab] };
};
go = function (route) {
    window.GatherMotion.navigate(prototypeRouteURL(route.replace(/^#?\/?/, '')));
};
const originalFileHydrate = hydrate;
hydrate = function (...args) {
    originalFileHydrate(...args);
    document.querySelectorAll('a[href^="#/"]').forEach(function (link) {
        const route = link.getAttribute('href').slice(2);
        link.href = prototypeRouteURL(route);
        link.removeAttribute('data-go');
    });
    const drawerButton = document.querySelector('.dock');
    if (drawerButton) drawerButton.hidden = true;
};
document.addEventListener('DOMContentLoaded', async function () {
    if (window.GatherAdminData?.supports(adminPageName)) await window.GatherAdminData.load(adminPageName);
    navigate();
    if (matchMedia('(prefers-reduced-motion: reduce)').matches) return;
    document.querySelector('.adm > main')?.animate(
        [{ opacity: .68 }, { opacity: 1 }],
        { duration: 220, easing: 'ease-out' }
    );
});

/* Standalone files use the sidebar instead of the prototype screen picker. */
drawerRefresh = function () {};
