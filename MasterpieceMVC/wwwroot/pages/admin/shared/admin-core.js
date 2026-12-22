/* The small base every admin page shares: helpers, icons, dialogs, messages, and drawing the page.
   Each page's own script replaces its admin...() view below and adds its actions to ACT and FORM. */
const $ = (selector, root = document) => root.querySelector(selector);
const $$ = (selector, root = document) => [...root.querySelectorAll(selector)];
const esc = value => String(value ?? '').replace(/[&<>"]/g, c => ({'&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;'}[c]));

/* ---------- icons and pictures ---------- */
const icon = (name, className = '') =>
    `<svg class="ic ${className}" viewBox="0 0 24 24" aria-hidden="true">${window.GatherArt.iconPaths[name] || ''}</svg>`;
const initials = name => name.split(' ').map(word => word[0]).join('').slice(0, 2).toUpperCase();
const av = (person, className = '') =>
    `<span class="av c${person.c} ${className}" title="${esc(person.name)}">${esc(initials(person.name))}</span>`;
// A photo from the server.
const pim = (picture, options = {}) =>
    `<div class="ph" style="${options.style || ''}"><img class="ok" src="${picture.src}" alt="${esc(picture.cap || '')}" loading="lazy"></div>`;

const ROOM_TYPES = {restaurant: 'Restaurant / Food', activity: 'Activity', tourism: 'Tourism / Trip', other: 'Something else'};
const typeOf = room => ({short: ROOM_TYPES[room.type] || ROOM_TYPES.other});
const hostOf = room => room.members.find(member => member.host) || room.members[0];

/* ---------- page state ---------- */
const S = {}, V = {}, ACT = {}, FORM = {};
let USERS = [], ROOMS = [], APLACES = [], REPORTS = [];
let CUR = {name: 'admin', args: ['']};

/* ---------- messages and dialogs ---------- */
function toast(message, iconName = 'check') {
    $$('.toast').forEach(node => node.remove());
    const node = document.createElement('div');
    node.className = 'toast';
    node.setAttribute('role', 'status');
    node.innerHTML = icon(iconName) + esc(message);
    document.body.appendChild(node);
    setTimeout(() => node.remove(), 2600);
}

function modal(html) {
    closeModal();
    const node = document.createElement('div');
    node.className = 'scrim';
    node.innerHTML = `<div class="modal" role="dialog">${html}</div>`;
    document.body.appendChild(node);
    return node;
}

function closeModal() {
    $$('.scrim').forEach(node => node.remove());
}
ACT.close = () => closeModal();

/* ---------- the admin frame ---------- */
const ADMIN_NAV = [['', 'Dashboard', 'grid'], ['users', 'Users', 'users'], ['rooms', 'Rooms', 'home'], ['places', 'Places', 'pin'],
    ['reports', 'Reports', 'flag'], ['partners', 'Partners', 'market'], ['stats', 'Statistics', 'chart'], ['settings', 'Settings', 'gear']];
// admin-workspace.js supplies the real frame (menu, title, waiting counts).
let admShell = (tab, title, subtitle, inner) => inner;
const kpi = (label, number, note, color) => `<div class="kpi rv z"><span class="cap mut">${label}</span>` +
    (typeof number === 'number' ? `<b data-count="${number}">0</b>` : `<b>${esc(number)}</b>`) +
    `<span class="sm" style="color:${color || 'var(--mint-d)'};font-weight:700">${note}</span></div>`;

let adminDash = () => '', adminUsers = () => '', adminRooms = () => '', adminPlaces = () => '',
    adminReports = () => '', adminStats = () => '', adminSettings = () => '';
V.admin = (tab = '') => ({'': adminDash, users: adminUsers, rooms: adminRooms, places: adminPlaces, reports: adminReports,
    stats: adminStats, settings: adminSettings}[tab] || adminDash)(tab);

/* ---------- drawing ---------- */
function render(keepPlace = false) {
    const scroll = keepPlace ? window.scrollY : 0;
    const root = $('#app');
    CUR = {name: 'admin', args: [adminTab()]};
    root.className = keepPlace ? 'noanim' : '';
    root.innerHTML = V.admin(...CUR.args);
    if (keepPlace) window.scrollTo(0, scroll);
    hydrate();
}
const rerender = () => render(true);

let revealWatcher = null;
// Fade cards in when they scroll into view, fill the bars, and point menu links at the real pages.
function hydrate() {
    revealWatcher?.disconnect();
    revealWatcher = new IntersectionObserver(entries => entries.forEach(entry => {
        if (!entry.isIntersecting) return;
        const node = entry.target;
        node.classList.add('vis');
        if (node.dataset.w !== undefined) setTimeout(() => { node.style.width = node.dataset.w + '%'; }, 80);
        if (node.dataset.h !== undefined) setTimeout(() => { node.style.height = node.dataset.h + '%'; }, 80);
        revealWatcher.unobserve(node);
    }), {threshold: .12, rootMargin: '0px 0px -6% 0px'});
    $$('.rv,[data-w],[data-h]').forEach(node => revealWatcher.observe(node));
    $$('a[href^="#/"]').forEach(link => { link.href = adminRouteURL(link.getAttribute('href').slice(2)); });
}

/* ---------- events ---------- */
document.addEventListener('click', event => {
    const button = event.target.closest('[data-act]');
    if (button) {
        ACT[button.dataset.act]?.(button, event);
        return;
    }
    if (event.target.classList?.contains('scrim')) closeModal();
});
document.addEventListener('keydown', event => { if (event.key === 'Escape') closeModal(); });
document.addEventListener('submit', event => {
    const form = event.target.closest('[data-form]');
    if (!form) return;
    event.preventDefault();
    FORM[form.dataset.form]?.(form);
});
