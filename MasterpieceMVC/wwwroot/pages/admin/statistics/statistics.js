/* STATISTICS — all values come from the dashboard endpoint. */
adminStats = () => {
    const data=GatherAdminData.dashboard();
    if(!data)return admShell('stats','Statistics','', '<div class="card admin-empty" role="alert"><h2>This page could not load</h2><p>Nothing was changed. Check your connection and try again.</p><button class="btn s mt16" data-act="adminreload">Try again</button></div>');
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

/* Live counters: every AI call this running app has made since it started (Codex's AiDiagnostics).
   Each request tries the main model exactly once, so main attempts = requests. The backup is tried only after that fails. */
const aiFeatureNames={Ranking:'Top 3 priorities',Wish:'Wish reading',PlanSentence:'Plan in a sentence',PlanBrief:'Share message',Recap:'Memory recap',
    Compromise:'Compromise assistant',Listing:'Listing draft',Search:'Describe-it search',Triage:'Report triage',Other:'Other'};
const aiFailureNames={RateLimited:'Provider limit reached (429)',HttpError:'Provider error',Timeout:'Took too long',Network:'Network problem',
    Invalid:'Answer failed the checks',Configuration:'Setup problem'};
const aiAnswered=attempt=>attempt.outcome==='Accepted'||attempt.outcome==='EmptyLabels';
const aiLiveSection=attempts=>{
    const total=rows=>rows.reduce((sum,row)=>sum+row.count,0);
    const main=attempts.filter(row=>!row.backup), backup=attempts.filter(row=>row.backup);
    const requests=total(main), answered=total(attempts.filter(aiAnswered));
    const heading='<h3 class="mt24">AI answers since the app last started</h3>';
    if(!requests)return heading+'<p class="mut sm">No AI calls since the app started. These counters start again from zero at every restart.</p>';
    const share=(part,whole)=>whole?Math.round(100*part/whole)+'%':'–';
    const failures=Object.entries(attempts.filter(row=>!aiAnswered(row)).reduce((sums,row)=>({...sums,[row.outcome]:(sums[row.outcome]||0)+row.count}),{})).sort((a,b)=>b[1]-a[1]);
    const features=[...new Set(attempts.map(row=>row.feature))].map(feature=>{
        const own=attempts.filter(row=>row.feature===feature);
        return {name:aiFeatureNames[feature]||feature,requests:total(own.filter(row=>!row.backup)),answered:total(own.filter(aiAnswered)),empty:total(own.filter(row=>row.outcome==='EmptyLabels'))};
    }).sort((a,b)=>b.requests-a.requests);
    return heading+`<p class="sm mut">Coverage only says how often the AI gave a usable answer. It does not say whether the answer was right.</p>
      <div class="grid g4 admin-metrics mt16">${kpi('Requests',requests,'needed the AI')}${kpi('Response coverage',share(answered,requests),'got a usable answer')}${kpi('Main model',`${total(main.filter(aiAnswered))} of ${requests}`,'tries answered')}${kpi('Backup model',backup.length?`${total(backup.filter(aiAnswered))} of ${total(backup)}`:'Not used','tries answered')}</div>
      <div class="admin-overview-grid mt24"><div><h3>By feature</h3><div class="admin-recent-list">${features.map(row=>`<div><span>${esc(row.name)}${row.empty?` · <small class="mut">${row.empty} answered with nothing found</small>`:''}</span><b>${row.answered} of ${row.requests}</b></div>`).join('')}</div></div>
      <div><h3>Failed tries</h3>${failures.length?'<div class="admin-recent-list">'+failures.map(([outcome,count])=>`<div><span>${esc(aiFailureNames[outcome]||outcome)}</span><b>${count}</b></div>`).join('')+'</div>':'<p class="mut sm">No failed tries.</p>'}</div></div>`;
};

/* X15: AI health. Loaded once from /admin/api/ai-health; undefined = loading, null = unavailable. */
let aiHealthData;
const aiHealthCard=()=>{
    if(aiHealthData===undefined)return '<section class="card mt24" aria-busy="true"><h2>AI health</h2><p class="mut">Loading…</p></section>';
    if(aiHealthData===null)return '<section class="card mt24"><h2>AI health</h2><div class="admin-empty"><p>AI health is unavailable.</p></div></section>';
    const d=aiHealthData;
    const source={groq:'AI',rules:'Rules',fake:'Offline demo'};
    const when=v=>new Date(v).toLocaleString('en-GB',{timeZone:'Asia/Amman',day:'numeric',month:'short',hour:'2-digit',minute:'2-digit'});
    const setup=d.setup?`<p class="sm mt16"><b>Setup now:</b> ${d.setup.offlineDemo?'offline demo (no AI calls)':d.setup.enabled?'AI on':'AI off'} · key ${d.setup.keyConfigured?'configured':'missing'} · ${d.setup.models} model${d.setup.models===1?'':'s'} (main${d.setup.models>1?' + backup':''}) · ${d.setup.attemptSeconds}s per try, ${d.setup.totalSeconds}s in total</p>`:'';
    const backup=`<p class="sm mut">The backup model made ${d.backupRankings} of these AI answers. ${d.ruleReasonRankings?`In ${d.ruleReasonRankings}, a reason written by the AI failed the checks. `:''}Members always see Gather's own reasons.</p>`;
    return `<section class="card mt24"><h2>AI health</h2>${setup}
      <p class="sm mut">Accuracy is not measured on this page. It comes from a separate benchmark with labelled test wishes (docs/ai-benchmark.md).</p>
      ${aiLiveSection(d.instanceAttempts||[])}
      <h3 class="mt24">Saved Top 3 rankings, last 7 days</h3><p class="sm mut">History from the database, one ranking per room. Gather calculates the scores and the order. "AI" means a model adjusted or confirmed how much each part counts; in older results it also gave the points and the order. "Rules" means no AI answer was used: nobody wrote a wish, or the AI was off, unavailable or failed the checks.</p>
      <div class="grid g4 admin-metrics mt16">${kpi('Rankings',d.rankings,'rooms ranked')}${kpi('AI used',d.aiPercent+'%','checked AI answer')}${kpi('Rules only',d.rulePercent+'%','AI not needed or not available')}${kpi('Offline demo',d.demoPercent+'%','no AI called')}</div>
      ${backup}<div class="admin-overview-grid mt24"><div><h3>Top fallback reasons</h3>${d.topFallbackReasons.length?'<div class="admin-recent-list">'+d.topFallbackReasons.map(r=>`<div><span>${esc(r.reason)}</span><b>${r.count}</b></div>`).join('')+'</div>':'<p class="mut sm">No fallbacks with a reason.</p>'}</div>
      <div><h3>Latest rankings</h3>${d.latest.length?'<div class="admin-recent-list">'+d.latest.map(r=>`<div><span>Room ${r.roomId} · ${esc(source[r.source]||r.source)}${r.note?' · <small class="mut">'+esc(r.note)+'</small>':''}</span><b>${esc(when(r.createdAt))}</b></div>`).join('')+'</div>':'<p class="mut sm">No rankings in the last 7 days.</p>'}</div></div></section>`;
};
fetch('/admin/api/ai-health',{headers:{Accept:'application/json','X-Requested-With':'XMLHttpRequest'}})
    .then(r=>r.ok?r.json():null).catch(()=>null)
    .then(data=>{aiHealthData=data;if(typeof rerender==='function')rerender();});
