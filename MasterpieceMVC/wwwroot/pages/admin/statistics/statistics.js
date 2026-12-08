/* STATISTICS — all values come from the dashboard endpoint. */
adminStats = () => {
    const data=GatherAdminData.dashboard();
    if(!data)return admShell('stats','Statistics','', '<div class="card admin-empty"><h3>Statistics unavailable</h3></div>');
    const sum=counts=>Object.values(counts).reduce((total,count)=>total+count,0);
    const rows=(labels,counts,statuses=false)=>labels.map(([key,label])=>`<div><span ${statuses?'class="chip sm '+({active:'mint',inactive:'lil',suspended:'coral',unverified:'lil'}[key])+'"':''}>${esc(label)}</span><b>${counts[key]||0}</b></div>`).join('');
    const users=[['active','Active'],['inactive','Inactive'],['suspended','Suspended'],['unverified','Unverified']];
    const stages=[['setup','Setup'],['prefs','Preferences'],['recs','Recommendations'],['vote','Voting'],['final','Final'],['done','Done']];
    const plans=Object.keys(data.activePerPlan).map(plan=>[plan,plan]);
    return admShell('stats','Statistics','Counts from Gather.',
        `<div class="grid g4 admin-metrics">${kpi('Users',sum(data.usersByStatus),'registered accounts')}${kpi('Rooms',sum(data.roomsByStage),'total rooms')}${kpi('Plans locked',(data.roomsByStage.final||0)+(data.roomsByStage.done||0),'final or completed')}${kpi('Open reports',data.openReports,'awaiting review')}</div>
        <div class="admin-overview-grid mt24"><section class="card"><h2>Rooms by stage</h2><div class="admin-recent-list">${rows(stages,data.roomsByStage)}</div></section><section class="card"><h2>Account status</h2><div class="admin-recent-list">${rows(users,data.usersByStatus,true)}</div></section></div>
        <section class="card mt24"><h2>Active subscriptions by plan</h2>${plans.length?'<div class="admin-recent-list">'+rows(plans,data.activePerPlan)+'</div>':'<div class="admin-empty"><p>Plan counts are unavailable.</p></div>'}</section>`);
};
