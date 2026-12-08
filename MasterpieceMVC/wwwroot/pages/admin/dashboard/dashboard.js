/* DASHBOARD — counts from the live admin summary. */
adminDash = () => {
    const data=GatherAdminData.dashboard();
    if(!data)return admShell('','Dashboard','', '<div class="card admin-empty"><h3>Dashboard data unavailable</h3></div>');
    const sum=counts=>Object.values(counts).reduce((total,count)=>total+count,0);
    return admShell('','Dashboard','Current activity and items that need attention.',
        `<div class="grid g4 admin-metrics">${kpi('Registered users',sum(data.usersByStatus),'accounts')}${kpi('Planning rooms',sum(data.roomsByStage)-(data.roomsByStage.done||0),'in progress')}${kpi('Pending subscriptions',data.pendingSubscriptions,'awaiting activation')}${kpi('Open reports',data.openReports,'awaiting review')}</div>
        <div class="admin-overview-grid mt24"><section class="card"><div class="row sp"><h2>Needs attention</h2><span class="chip but">Review queue</span></div><a class="admin-queue-link" href="#/admin/partners"><span>${icon('users')}Partner applications</span><b>${data.pendingApplications}</b>${icon('arrow')}</a><a class="admin-queue-link" href="#/admin/reports"><span>${icon('flag')}Open reports</span><b>${data.openReports}</b>${icon('arrow')}</a><a class="admin-queue-link" href="../partners/partners.html?tab=subscriptions"><span>${icon('wallet')}Subscriptions to activate</span><b>${data.pendingSubscriptions}</b>${icon('arrow')}</a></section>
        <section class="card admin-overview-note"><span class="admin-eyebrow">ONE CONNECTED WORKSPACE</span><h2>A clearer view of Gather.</h2><p>Review partner approvals, listings and reports from the admin workspace.</p><a class="btn s" href="#/admin/stats">View statistics ${icon('arrow')}</a></section></div>
        <section class="card mt24"><div class="row sp"><h2>Recent rooms</h2><a class="link sm" href="#/admin/rooms">Manage rooms →</a></div><div class="admin-recent-list">${data.recentRooms.map(room=>`<div><span>${esc(room.name)}</span><span class="chip sm ${room.status==='Active'?'mint':'coral'}">${room.status}</span></div>`).join('') || '<p class="mut">No rooms yet.</p>'}</div></section>`);
};
