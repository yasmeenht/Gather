/* Admin page addresses, and starting the page once its records have loaded. */
const adminPageName = document.body.dataset.adminPage;
const adminRootURL = new URL('../', document.currentScript.src);
const projectPagesURL = new URL('../../', document.currentScript.src);
// Menu key -> page folder, where the two differ.
const adminPageNames = {'': 'dashboard', stats: 'statistics'};

function adminTab() {
    return Object.keys(adminPageNames).find(key => adminPageNames[key] === adminPageName) ?? adminPageName;
}

function adminRouteURL(route) {
    const [name, section = ''] = route.split('/');
    const inAdmin = name === 'admin';
    const page = inAdmin ? adminPageNames[section] || section : name || 'home';
    return new URL(page + '/' + page + '.html', inAdmin ? adminRootURL : projectPagesURL).href;
}

document.addEventListener('DOMContentLoaded', async () => {
    await window.GatherAdminData.start(adminPageName);
    render();
    if (matchMedia('(prefers-reduced-motion: reduce)').matches) return;
    document.querySelector('.adm > main')?.animate([{opacity: .68}, {opacity: 1}], {duration: 220, easing: 'ease-out'});
});
