/* STATISTICS — all values come from the dashboard endpoint. */
adminStats = () => {
    const data=GatherAdminData.dashboard();
    if(!data)return admShell('stats','Statistics','', '<div class="card admin-empty"><h3>Statistics unavailable</h3></div>');
    const sum=counts=>Object.values(counts).reduce((total,count)=>total+count,0);
    const rows=(labels,counts,statuses=false)=>labels.map(([key,label])=>`<div><span ${statuses?'class="chip sm '+({active:'mint',inactive:'lil',suspended:'coral',unverified:'lil'}[key])+'"':''}>${esc(label)}</span><b>${counts[key]||0}</b></div>`).join('');
    const users=[['active','Active'],['inactive','Inactive'],['suspended','Suspended'],['unverified','Unverified']];
    const stages=[['setup','Setup'],['prefs','Preferences'],['recs','Recommendations'],['vote','Voting'],['final','Final'],['done','Done']];
    const plans=Object.keys(data.activePerPlan).map(plan=>[plan,{trial:'Free month',monthly:'Monthly',yearly:'Yearly'}[plan]||plan]);
    return admShell('stats','Statistics','Counts from Gather.',
        `<div class="grid g4 admin-metrics">${kpi('Users',sum(data.usersByStatus),'registered accounts')}${kpi('Rooms',sum(data.roomsByStage),'total rooms')}${kpi('Plans locked',(data.roomsByStage.final||0)+(data.roomsByStage.done||0),'final or completed')}${kpi('Open reports',data.openReports,'awaiting review')}</div>
        <div class="admin-overview-grid mt24"><section class="card"><h2>Rooms by stage</h2><div class="admin-recent-list">${rows(stages,data.roomsByStage)}</div></section><section class="card"><h2>Account status</h2><div class="admin-recent-list">${rows(users,data.usersByStatus,true)}</div></section></div>
        <section class="card mt24"><h2>Active subscriptions by plan</h2>${plans.length?'<div class="admin-recent-list">'+rows(plans,data.activePerPlan)+'</div>':'<div class="admin-empty"><p>Plan counts are unavailable.</p></div>'}</section>${aiHealthCard()}`);
};

/* X15: AI health. Loaded once from /admin/api/ai-health; undefined = loading, null = unavailable. */
let aiHealthData;
const aiHealthCard=()=>{
    if(aiHealthData===undefined)return '<section class="card mt24" aria-busy="true"><h2>AI health · last 7 days</h2><p class="mut">Loading…</p></section>';
    if(aiHealthData===null)return '<section class="card mt24"><h2>AI health · last 7 days</h2><div class="admin-empty"><p>AI health is unavailable.</p></div></section>';
    const d=aiHealthData;
    const source={groq:'AI',rules:'Rules',fake:'Offline demo'};
    const when=v=>new Date(v).toLocaleString('en-GB',{timeZone:'Asia/Amman',day:'numeric',month:'short',hour:'2-digit',minute:'2-digit'});
    const setup=d.setup?`<p class="sm mt16"><b>Setup now:</b> ${d.setup.offlineDemo?'offline demo (no AI calls)':d.setup.enabled?'AI on':'AI off'} · key ${d.setup.keyConfigured?'configured':'missing'} · ${d.setup.models} model${d.setup.models===1?'':'s'} (main${d.setup.models>1?' + backup':''}) · ${d.setup.attemptSeconds}s per try, ${d.setup.totalSeconds}s in total</p>`:'';
    const backup=`<p class="sm mut">Backup model saved ${d.backupRankings} ranking${d.backupRankings===1?'':'s'} · Gather's own reasons replaced AI reasons in ${d.ruleReasonRankings}.</p>`;
    return `<section class="card mt24"><h2>AI health · last 7 days</h2><p class="sm mut">One ranking per room. "Rules" means Gather's rules ranked the options because AI was off or its answer failed the checks.</p>
      <div class="grid g4 admin-metrics mt16">${kpi('Rankings',d.rankings,'rooms ranked')}${kpi('AI ranked',d.aiPercent+'%','checked AI answer')}${kpi('Rule fallback',d.rulePercent+'%','AI off or rejected')}${kpi('Offline demo',d.demoPercent+'%','no AI called')}</div>
      ${setup}${backup}<div class="admin-overview-grid mt24"><div><h3>Top fallback reasons</h3>${d.topFallbackReasons.length?'<div class="admin-recent-list">'+d.topFallbackReasons.map(r=>`<div><span>${esc(r.reason)}</span><b>${r.count}</b></div>`).join('')+'</div>':'<p class="mut sm">No fallbacks with a reason.</p>'}</div>
      <div><h3>Latest rankings</h3>${d.latest.length?'<div class="admin-recent-list">'+d.latest.map(r=>`<div><span>Room ${r.roomId} · ${esc(source[r.source]||r.source)}${r.note?' · <small class="mut">'+esc(r.note)+'</small>':''}</span><b>${esc(when(r.createdAt))}</b></div>`).join('')+'</div>':'<p class="mut sm">No rankings in the last 7 days.</p>'}</div></div></section>`;
};
fetch('/admin/api/ai-health',{headers:{Accept:'application/json','X-Requested-With':'XMLHttpRequest'}})
    .then(r=>r.ok?r.json():null).catch(()=>null)
    .then(data=>{aiHealthData=data;if(typeof rerender==='function')rerender();});
