/* PARTNERS SUMMARY: shows the Partner Hub's numbers inside the Gather admin pages.

   The Partner Hub saves everything in ONE place: window.GatherPreviewState key "gather.partners.v1"
   (written by assets/partners-store.js). This file only READS that saved text. It never
   writes to it and never keeps a second copy, so the Hub stays the single source of truth.

   What this file does, in order:
   1. READ      turn the saved text into simple counts (or null when nothing is saved yet)
   2. SIDEBAR   a small number on the "Partners" link when applications are waiting
   3. DASHBOARD the Partners cards (used by dashboard.js)
   4. STATISTICS the Partners card (used by statistics.js)
   5. LIVE      redraw when the Hub saves in another tab

   Load this file after admin-state.js and before the page's own script. */

/* ---------- 1. READ ---------- */

const PARTNERS_STORAGE_KEY = 'gather.partners.v1';
const PARTNER_TYPES = [['restaurant', 'Restaurants'], ['activity', 'Activity providers'], ['guide', 'Tour guides'], ['events', 'Event organizers']];

// window.GatherPreviewState keeps text only, so the Hub saved its data with JSON.stringify. JSON.parse turns it back.
function readPartnerSnapshot() {
    try {
        const snapshot = JSON.parse(window.GatherPreviewState.getItem(PARTNERS_STORAGE_KEY));
        return snapshot && Array.isArray(snapshot.requests) ? snapshot : null;
    } catch (error) {
        return null; // nothing saved, damaged text, or the browser blocks storage
    }
}

// A partner is "live" when it is approved (not suspended), subscribed, and its owner switched the listing on.
function isPartnerLive(request, workspaces) {
    const workspace = workspaces[request.id];
    return request.status === 'approved' && Boolean(workspace && workspace.published) &&
        GatherProviders.hasSubscription(request.id, workspace);
}

// Returns the counts the admin pages need, or null if the Hub has never saved anything here.
function readPartnerSummary() {
    const snapshot = readPartnerSnapshot();
    if (!snapshot) return null;
    const workspaces = snapshot.workspaces || {};
    const countStatus = status => snapshot.requests.filter(request => request.status === status).length;
    const byType = PARTNER_TYPES.map(([typeId, label]) => {
        const ofType = snapshot.requests.filter(request => request.typeId === typeId);
        return {
            typeId, label,
            approved: ofType.filter(request => request.status === 'approved').length,
            live: ofType.filter(request => isPartnerLive(request, workspaces)).length
        };
    });
    return {
        total: snapshot.requests.length,
        pending: countStatus('pending'), approved: countStatus('approved'),
        rejected: countStatus('rejected'), suspended: countStatus('suspended'),
        live: snapshot.requests.filter(request => isPartnerLive(request, workspaces)).length,
        byType
    };
}

/* ---------- 2. SIDEBAR ---------- */

// Wraps the admin shell (the sidebar and page frame) once more to add the pending number.
const shellWithoutPartnerBadge = admShell;
admShell = function (...args) {
    const html = shellWithoutPartnerBadge(...args);
    const summary = readPartnerSummary();
    if (!summary || summary.pending === 0) return html;
    const badge = `<i class="partner-badge" title="${summary.pending} applications waiting for review">${summary.pending}</i>`;
    return html.replace('<span>Partners</span></a>', '<span>Partners</span>' + badge + '</a>');
};

/* ---------- 3. DASHBOARD ---------- */

// Shown when the Hub has not been opened yet in this browser, so there is nothing to count.
function emptyPartnersCard() {
    return `<div class="card mt24"><div class="row sp"><h3>Partners</h3><a class="link sm" href="#/admin/partners">Manage partners</a></div>
        <p class="mut mt16">No partner registrations have arrived in this preview yet.</p></div>`;
}

function partnerDashboardCards() {
    const summary = readPartnerSummary();
    if (!summary) return emptyPartnersCard();
    return `<div class="card mt24"><div class="row sp"><h3>Partners</h3><a class="link sm" href="#/admin/partners">Manage partners</a></div>
        <div class="grid g4 mt16">${kpi('Pending applications', summary.pending, 'waiting for review', 'var(--coral-d)')}${kpi('Approved partners', summary.approved, 'of ' + summary.total + ' applications')}${kpi('Live on Gather', summary.live, 'published listings')}${kpi('Suspended', summary.suspended, 'paused by an admin', 'var(--coral-d)')}</div></div>`;
}

/* ---------- 4. STATISTICS ---------- */

function partnerStatisticsCard() {
    const summary = readPartnerSummary();
    if (!summary) return emptyPartnersCard();
    const barColors = ['var(--cob)', 'var(--lil-d)', 'var(--mint-d)', 'var(--coral)'];
    const mostApproved = Math.max(1, ...summary.byType.map(type => type.approved));
    const rows = summary.byType.map((type, index) => {
        const width = Math.round(type.approved / mostApproved * 100); // the longest bar is the type with the most partners
        return `<div><div class="row sp sm b"><span>${type.label}</span><span>${type.approved} approved · ${type.live} live</span></div>
            <div class="vb mt8"><i data-w="${width}" data-delay="${200 + index * 150}" style="background:${barColors[index]}"></i></div></div>`;
    }).join('');
    return `<div class="card mt24"><div class="row sp"><h3>Partners on Gather</h3><a class="link sm" href="#/admin/partners">Manage partners</a></div>
        <div class="row g16 w mt16"><span class="chip but">${summary.pending} pending</span><span class="chip mint">${summary.approved} approved</span><span class="chip coral">${summary.rejected} rejected</span><span class="chip coral">${summary.suspended} suspended</span><span class="chip line">${summary.live} live</span></div>
        <div class="col mt16" style="gap:14px">${rows}</div></div>`;
}

/* ---------- 5. LIVE ---------- */

// The "storage" event fires in this tab when ANOTHER tab (the Partner Hub) saves.
// Only the dashboard and statistics pages redraw, so typing in other admin pages is never interrupted.
window.addEventListener('storage', event => {
    const showsPartnerNumbers = ['dashboard', 'statistics'].includes(document.body.dataset.adminPage);
    if (event.key === PARTNERS_STORAGE_KEY && showsPartnerNumbers && typeof rerender === 'function') rerender();
});
